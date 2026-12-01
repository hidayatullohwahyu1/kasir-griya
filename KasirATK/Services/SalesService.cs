using Dapper;
using KasirATK.Data;
using KasirATK.Models;

namespace KasirATK.Services;

public static class SalesService
{
    private class StockRow
    {
        public string Name { get; set; } = "";
        public long Stock { get; set; }
        public string BaseUnit { get; set; } = "";
    }

    private class MovementRow
    {
        public long ProductId { get; set; }
        public long QtyChange { get; set; }
    }

    private class OrderInfo
    {
        public string Status { get; set; } = "";
        public long? CustomerId { get; set; }
    }

    /// <summary>
    /// Menyimpan satu nota dalam SATU transaksi database: nota + detail + pembayaran + pergerakan stok.
    /// Mendukung bayar sebagian (sisa menjadi piutang, wajib ada pelanggan) dan pengambilan pesanan
    /// (DP yang sudah masuk dihitung sebagai pembayaran nota ini).
    /// Jika ada satu langkah gagal, semuanya dibatalkan. Cetak nota tidak dilakukan di sini.
    /// </summary>
    public static SaleResult Save(SaleRequest req)
    {
        var lines = req.Lines;
        if (lines.Count == 0) throw new InvalidOperationException("Keranjang masih kosong.");
        if (lines.Any(l => l.Quantity <= 0)) throw new InvalidOperationException("Ada baris dengan jumlah 0 atau kurang.");

        long subtotal = lines.Sum(l => l.LineTotal);
        long discount = req.Discount;
        if (discount < 0 || discount > subtotal) throw new InvalidOperationException("Diskon tidak valid.");
        long total = subtotal - discount;

        var method = req.Method.ToUpperInvariant();
        if (method is not ("TUNAI" or "TRANSFER" or "QRIS")) throw new InvalidOperationException("Metode bayar tidak dikenal.");

        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            // 0. Pesanan (jika ada): DP yang sudah masuk
            long? customerId = req.CustomerId;
            long dp = 0;
            if (req.OrderId is long orderId)
            {
                var order = conn.QuerySingleOrDefault<OrderInfo>(
                    "SELECT status, customer_id FROM orders WHERE id = @orderId", new { orderId }, tx)
                    ?? throw new InvalidOperationException("Pesanan tidak ditemukan.");
                if (order.Status is "DIAMBIL" or "BATAL")
                    throw new InvalidOperationException("Pesanan ini sudah diambil atau dibatalkan.");

                dp = conn.ExecuteScalar<long>(
                    "SELECT IFNULL(SUM(amount), 0) FROM payments WHERE order_id = @orderId AND sale_id IS NULL",
                    new { orderId }, tx);
                customerId = order.CustomerId;
                if (dp > total)
                    throw new InvalidOperationException(
                        $"DP (Rp {dp:N0}) melebihi total nota (Rp {total:N0}). Tambah item atau kembalikan selisih DP lebih dulu.");
            }

            long due = total - dp;                          // yang masih harus dibayar
            long paidNow = req.PaidNow ?? due;
            if (paidNow < 0 || paidNow > due) throw new InvalidOperationException("Jumlah dibayar tidak valid.");
            if (paidNow < due && customerId == null)
                throw new InvalidOperationException("Pilih pelanggan untuk transaksi yang belum lunas.");
            if (method == "TUNAI" && req.Received < paidNow)
                throw new InvalidOperationException("Uang diterima kurang dari jumlah yang dibayar.");

            long change = method == "TUNAI" ? req.Received - paidNow : 0;
            long remaining = due - paidNow;
            string paymentStatus = remaining == 0 ? "LUNAS" : (dp + paidNow > 0 ? "SEBAGIAN" : "BELUM");

            // 1. Kebutuhan stok (barang + bahan jasa) digabung per produk
            var need = new Dictionary<long, long>();
            void Need(long? id, long qty)
            {
                if (id is long pid && qty > 0) need[pid] = need.GetValueOrDefault(pid) + qty;
            }
            foreach (var l in lines)
            {
                Need(l.ProductId, l.BaseQty);
                Need(l.MaterialProductId, l.MaterialQty * l.Quantity);
            }

            var negativeOk = req.AllowNegative ||
                conn.ExecuteScalar<string?>("SELECT value FROM settings WHERE key = 'allow_negative_stock'", transaction: tx) == "1";
            if (!negativeOk)
            {
                var problems = new List<string>();
                foreach (var (pid, qty) in need)
                {
                    var row = conn.QuerySingle<StockRow>(
                        "SELECT name, stock, base_unit FROM products WHERE id = @pid", new { pid }, tx);
                    if (row.Stock < qty)
                        problems.Add($"{row.Name}: stok {row.Stock} {row.BaseUnit}, dibutuhkan {qty}");
                }
                if (problems.Count > 0) throw new InsufficientStockException(problems);
            }

            // 2. Nomor nota unik
            var now = DateTime.Now;
            var nowText = now.ToString("yyyy-MM-dd HH:mm:ss");
            var prefix = conn.ExecuteScalar<string?>("SELECT value FROM settings WHERE key = 'invoice_prefix'", transaction: tx);
            if (string.IsNullOrWhiteSpace(prefix)) prefix = "INV";
            var head = $"{prefix}-{now:yyyyMMdd}-";
            var seq = conn.ExecuteScalar<long>(
                // Rentang (bukan LIKE) agar memakai indeks UNIQUE invoice_no: tidak memindai semua nota.
                "SELECT IFNULL(MAX(CAST(substr(invoice_no, -4) AS INTEGER)), 0) + 1 FROM sales WHERE invoice_no >= @lo AND invoice_no <= @hi",
                new { lo = head, hi = head + "~" }, tx);
            var invoiceNo = head + seq.ToString("D4");

            // 3. Kepala nota
            var saleId = conn.ExecuteScalar<long>(@"
                INSERT INTO sales (invoice_no, sale_date, customer_id, subtotal, discount, total, payment_status, status,
                                   cash_received, change_given, created_by)
                VALUES (@invoiceNo, @nowText, @customerId, @subtotal, @discount, @total, @paymentStatus, 'SELESAI',
                        @cashReceived, @change, @userId);
                SELECT last_insert_rowid();",
                new
                {
                    invoiceNo, nowText, customerId, subtotal, discount, total, paymentStatus, userId = req.UserId,
                    cashReceived = (method == "TUNAI" && paidNow > 0) ? (long?)req.Received : null,
                    change = (method == "TUNAI" && paidNow > 0) ? (long?)change : null
                }, tx);

            // 4. Detail + pergerakan stok
            foreach (var l in lines)
            {
                conn.Execute(@"
                    INSERT INTO sale_items (sale_id, item_type, product_id, variant_id, item_name, unit_name,
                                            quantity, base_qty, unit_price, unit_cost, line_total)
                    VALUES (@saleId, @ItemType, @ProductId, @VariantId, @ItemName, @UnitName,
                            @Quantity, @baseQty, @UnitPrice, @UnitCost, @LineTotal)",
                    new
                    {
                        saleId, l.ItemType, l.ProductId, l.VariantId, l.ItemName, l.UnitName,
                        l.Quantity, baseQty = l.ItemType == "PRODUCT" ? l.BaseQty : l.Quantity,
                        l.UnitPrice, l.UnitCost, l.LineTotal
                    }, tx);

                if (l.ProductId is long productId)
                    MoveStock(conn, tx, productId, nowText, "SALE", -l.BaseQty, saleId, invoiceNo, req.UserId);

                if (l.MaterialProductId is long matId && l.MaterialQty > 0)
                    MoveStock(conn, tx, matId, nowText, "SERVICE_USE", -(l.MaterialQty * l.Quantity), saleId, invoiceNo, req.UserId);
            }

            // 5. Pembayaran (hanya yang benar-benar diakui; kembalian tidak dicatat)
            if (paidNow > 0)
                conn.Execute(@"
                    INSERT INTO payments (sale_id, paid_at, method, amount, created_by)
                    VALUES (@saleId, @nowText, @method, @paidNow, @userId)",
                    new { saleId, nowText, method, paidNow, userId = req.UserId }, tx);

            // 6. Pesanan: DP dipindahkan ke nota ini, pesanan ditandai DIAMBIL
            if (req.OrderId is long oid)
            {
                conn.Execute("UPDATE payments SET sale_id = @saleId WHERE order_id = @oid AND sale_id IS NULL",
                    new { saleId, oid }, tx);
                conn.Execute("UPDATE orders SET status = 'DIAMBIL', sale_id = @saleId WHERE id = @oid",
                    new { saleId, oid }, tx);
            }

            tx.Commit();
            return new SaleResult(saleId, invoiceNo, total, change, remaining);
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    /// <summary>
    /// Membatalkan nota (VOID). Hanya Pemilik. Stok dikembalikan dengan membalik SEMUA pergerakan
    /// stok milik nota itu. Semua pembayaran yang sudah masuk (termasuk DP dan cicilan) dibalik
    /// dengan baris minus supaya kas tetap cocok; uangnya perlu dikembalikan ke pelanggan.
    /// </summary>
    public static void Void(long saleId, string reason, long userId)
    {
        if (AuthService.CurrentUser?.IsOwner != true)
            throw new InvalidOperationException("Hanya Pemilik yang boleh membatalkan nota.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Alasan pembatalan wajib diisi.");

        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            var sale = conn.QuerySingleOrDefault<SaleRow>(
                "SELECT id, invoice_no, status FROM sales WHERE id = @saleId", new { saleId }, tx)
                ?? throw new InvalidOperationException("Nota tidak ditemukan.");
            if (sale.Status != "SELESAI") throw new InvalidOperationException("Nota ini sudah dibatalkan.");

            var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            var moves = conn.Query<MovementRow>(@"
                SELECT product_id, qty_change FROM stock_movements
                WHERE ref_type = 'sale' AND ref_id = @saleId AND type IN ('SALE', 'SERVICE_USE')",
                new { saleId }, tx).ToList();
            foreach (var m in moves)
                MoveStock(conn, tx, m.ProductId, now, "VOID", -m.QtyChange, saleId, "VOID " + sale.InvoiceNo, userId);

            conn.Execute(@"
                INSERT INTO payments (sale_id, paid_at, method, amount, created_by)
                SELECT sale_id, @now, method, -amount, @userId FROM payments WHERE sale_id = @saleId AND amount > 0",
                new { now, userId, saleId }, tx);

            conn.Execute(@"
                UPDATE sales SET status = 'VOID', void_reason = @reason, voided_at = @now, voided_by = @userId
                WHERE id = @saleId", new { reason = reason.Trim(), now, userId, saleId }, tx);

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public static List<SaleRow> ListSales(DateTime from, DateTime to, string? invoiceQuery)
    {
        using var conn = Database.Open();
        return conn.Query<SaleRow>(@"
            SELECT s.id, s.invoice_no, s.sale_date, s.subtotal, s.discount, s.total,
                   s.payment_status, s.status, s.void_reason, u.name AS cashier_name,
                   c.name AS customer_name,
                   IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.sale_id = s.id), 0) AS paid_amount
            FROM sales s
            JOIN users u ON u.id = s.created_by
            LEFT JOIN customers c ON c.id = s.customer_id
            WHERE s.sale_date >= @from AND s.sale_date <= @to
              AND (@q = '' OR s.invoice_no LIKE @like OR IFNULL(c.name, '') LIKE @like)
            ORDER BY s.sale_date DESC, s.id DESC",
            new
            {
                from = from.ToString("yyyy-MM-dd") + " 00:00:00",
                to = to.ToString("yyyy-MM-dd") + " 23:59:59",
                q = (invoiceQuery ?? "").Trim(),
                like = "%" + (invoiceQuery ?? "").Trim() + "%"
            }).ToList();
    }

    public static List<SaleItemRow> GetItems(long saleId)
    {
        using var conn = Database.Open();
        return conn.Query<SaleItemRow>(@"
            SELECT item_name, unit_name, quantity, unit_price, line_total
            FROM sale_items WHERE sale_id = @saleId ORDER BY id", new { saleId }).ToList();
    }

    private static void MoveStock(Microsoft.Data.Sqlite.SqliteConnection conn, Microsoft.Data.Sqlite.SqliteTransaction tx,
        long productId, string at, string type, long qtyChange, long saleId, string note, long userId)
    {
        conn.Execute("UPDATE products SET stock = stock + @qtyChange WHERE id = @productId",
            new { qtyChange, productId }, tx);
        conn.Execute(@"
            INSERT INTO stock_movements (product_id, moved_at, type, qty_change, ref_type, ref_id, note, created_by)
            VALUES (@productId, @at, @type, @qtyChange, 'sale', @saleId, @note, @userId)",
            new { productId, at, type, qtyChange, saleId, note, userId }, tx);
    }
}
