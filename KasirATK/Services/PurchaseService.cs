using Dapper;
using KasirATK.Data;
using KasirATK.Models;

namespace KasirATK.Services;

public static class PurchaseService
{
    private class ProductRow
    {
        public long Stock { get; set; }
        public long AvgCost { get; set; }
    }

    public static List<string> ListSuppliers()
    {
        using var conn = Database.Open();
        return conn.Query<string>("SELECT name FROM suppliers ORDER BY name").ToList();
    }

    /// <summary>
    /// Menyimpan pembelian dalam SATU transaksi database. Untuk tiap barang:
    /// stok bertambah (satuan terkecil), pergerakan stok PURCHASE tercatat, dan HPP rata-rata tertimbang diperbarui:
    ///   hpp_baru = (stok_lama x hpp_lama + total_baris) / (stok_lama + jumlah_masuk)
    /// Stok lama yang minus atau nol dianggap 0 untuk perhitungan HPP.
    /// </summary>
    public static string Save(IReadOnlyList<PurchaseLine> lines, string? supplierName, DateTime date, string? note, long userId)
    {
        if (lines.Count == 0) throw new InvalidOperationException("Belum ada barang yang dibeli.");
        if (lines.Any(l => l.Quantity <= 0)) throw new InvalidOperationException("Ada baris dengan jumlah 0 atau kurang.");
        if (lines.Any(l => l.UnitPrice <= 0)) throw new InvalidOperationException("Harga beli harus lebih dari 0.");

        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            long? supplierId = null;
            if (!string.IsNullOrWhiteSpace(supplierName))
            {
                var name = supplierName.Trim();
                supplierId = conn.ExecuteScalar<long?>(
                    "SELECT id FROM suppliers WHERE name = @name COLLATE NOCASE", new { name }, tx);
                supplierId ??= conn.ExecuteScalar<long>(
                    "INSERT INTO suppliers (name) VALUES (@name); SELECT last_insert_rowid();", new { name }, tx);
            }

            var when = date.Date.Add(DateTime.Now.TimeOfDay).ToString("yyyy-MM-dd HH:mm:ss");
            var head = $"BL-{date:yyyyMMdd}-";
            var seq = conn.ExecuteScalar<long>(
                "SELECT IFNULL(MAX(CAST(substr(purchase_no, -4) AS INTEGER)), 0) + 1 FROM purchases WHERE purchase_no LIKE @like",
                new { like = head + "%" }, tx);
            var purchaseNo = head + seq.ToString("D4");
            long total = lines.Sum(l => l.LineTotal);

            var purchaseId = conn.ExecuteScalar<long>(@"
                INSERT INTO purchases (purchase_no, purchase_date, supplier_id, total, note, created_by)
                VALUES (@purchaseNo, @when, @supplierId, @total, @note, @userId);
                SELECT last_insert_rowid();",
                new { purchaseNo, when, supplierId, total, note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(), userId }, tx);

            foreach (var l in lines)
            {
                var p = conn.QuerySingle<ProductRow>(
                    "SELECT stock, avg_cost FROM products WHERE id = @id", new { id = l.ProductId }, tx);

                long oldStock = Math.Max(p.Stock, 0);
                long newAvg = (long)Math.Round(
                    ((decimal)oldStock * p.AvgCost + l.LineTotal) / (oldStock + l.BaseQty),
                    MidpointRounding.AwayFromZero);

                conn.Execute(@"
                    INSERT INTO purchase_items (purchase_id, product_id, unit_name, quantity, base_qty, unit_price, line_total)
                    VALUES (@purchaseId, @ProductId, @UnitName, @Quantity, @baseQty, @UnitPrice, @lineTotal)",
                    new { purchaseId, l.ProductId, l.UnitName, l.Quantity, baseQty = l.BaseQty, l.UnitPrice, lineTotal = l.LineTotal }, tx);

                conn.Execute("UPDATE products SET stock = stock + @q, avg_cost = @avg WHERE id = @id",
                    new { q = l.BaseQty, avg = newAvg, id = l.ProductId }, tx);

                conn.Execute(@"
                    INSERT INTO stock_movements (product_id, moved_at, type, qty_change, ref_type, ref_id, note, created_by)
                    VALUES (@id, @when, 'PURCHASE', @q, 'purchase', @purchaseId, @purchaseNo, @userId)",
                    new { id = l.ProductId, when, q = l.BaseQty, purchaseId, purchaseNo, userId }, tx);
            }

            tx.Commit();
            return purchaseNo;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public static List<PurchaseRow> List(DateTime from, DateTime to, string? query)
    {
        using var conn = Database.Open();
        var q = (query ?? "").Trim();
        return conn.Query<PurchaseRow>(@"
            SELECT p.id, p.purchase_no, p.purchase_date, s.name AS supplier_name, p.total, p.note, u.name AS user_name
            FROM purchases p
            LEFT JOIN suppliers s ON s.id = p.supplier_id
            JOIN users u ON u.id = p.created_by
            WHERE p.purchase_date >= @from AND p.purchase_date <= @to
              AND (@q = '' OR p.purchase_no LIKE @like OR IFNULL(s.name, '') LIKE @like)
            ORDER BY p.purchase_date DESC, p.id DESC",
            new
            {
                from = from.ToString("yyyy-MM-dd") + " 00:00:00",
                to = to.ToString("yyyy-MM-dd") + " 23:59:59",
                q, like = "%" + q + "%"
            }).ToList();
    }

    public static List<PurchaseItemRow> GetItems(long purchaseId)
    {
        using var conn = Database.Open();
        return conn.Query<PurchaseItemRow>(@"
            SELECT pr.name AS item_name, i.unit_name, i.quantity, i.unit_price, i.line_total
            FROM purchase_items i JOIN products pr ON pr.id = i.product_id
            WHERE i.purchase_id = @purchaseId ORDER BY i.id", new { purchaseId }).ToList();
    }
}
