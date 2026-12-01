using Dapper;
using KasirATK.Data;

namespace KasirATK.Services;

public class ReportSummary
{
    public int SaleCount { get; set; }
    public long Subtotal { get; set; }
    public long Discount { get; set; }
    public long Revenue { get; set; }           // omzet = total nota (tanpa VOID)
    public long Cogs { get; set; }              // HPP
    public long GrossProfit => Revenue - Cogs;
    public long OperatingExpenses { get; set; }
    public long NetProfit => GrossProfit - OperatingExpenses;
    public int VoidCount { get; set; }
    public long VoidTotal { get; set; }
    public long StockPurchases { get; set; }     // nilai pembelian stok (informasi, bukan biaya)
    public long ReceivablesOpen { get; set; }    // piutang saat ini (bukan per periode)
    public Dictionary<string, long> CashIn { get; } = new();   // pembayaran diterima per metode (bersih)
    public long TotalReceived => CashIn.Values.Sum();
}

/// <summary>Perhitungan laporan. Semua SQL berupa konstanta supaya mudah diuji.</summary>
public static class ReportService
{
    // ---- ringkasan
    public const string SqlSales = @"
        SELECT COUNT(*) AS n, IFNULL(SUM(subtotal), 0) AS subtotal, IFNULL(SUM(discount), 0) AS discount, IFNULL(SUM(total), 0) AS total
        FROM sales WHERE status = 'SELESAI' AND sale_date >= @a AND sale_date <= @b";

    public const string SqlCogs = @"
        SELECT IFNULL(SUM(si.unit_cost * si.quantity), 0)
        FROM sale_items si JOIN sales s ON s.id = si.sale_id
        WHERE s.status = 'SELESAI' AND s.sale_date >= @a AND s.sale_date <= @b";

    public const string SqlVoid = @"
        SELECT COUNT(*) AS n, IFNULL(SUM(total), 0) AS total
        FROM sales WHERE status = 'VOID' AND sale_date >= @a AND sale_date <= @b";

    public const string SqlOperatingExpenses = @"
        SELECT IFNULL(SUM(amount), 0) FROM expenses
        WHERE expense_date >= @a AND expense_date <= @b
          AND category NOT IN ('Pembelian stok', 'Tambah kas', 'Ambil kas pemilik')";

    public const string SqlPurchases = @"
        SELECT IFNULL(SUM(total), 0) FROM purchases WHERE purchase_date >= @a AND purchase_date <= @b";

    public const string SqlPaymentsByMethod = @"
        SELECT method, IFNULL(SUM(amount), 0) AS total FROM payments
        WHERE paid_at >= @a AND paid_at <= @b GROUP BY method ORDER BY method";

    public const string SqlReceivablesOpen = @"
        SELECT IFNULL(SUM(s.total - IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.sale_id = s.id), 0)), 0)
        FROM sales s WHERE s.status = 'SELESAI' AND s.payment_status <> 'LUNAS'";

    // ---- sheet
    public const string SqlSheetSales = @"
        SELECT s.invoice_no AS [No. Nota], s.sale_date AS [Tanggal], IFNULL(c.name, '') AS [Pelanggan],
               s.subtotal AS [Subtotal], s.discount AS [Diskon], s.total AS [Total],
               IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.sale_id = s.id), 0) AS [Dibayar],
               CASE WHEN s.status = 'SELESAI'
                    THEN s.total - IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.sale_id = s.id), 0) ELSE 0 END AS [Sisa],
               s.payment_status AS [Status Bayar], s.status AS [Status], IFNULL(s.void_reason, '') AS [Alasan VOID],
               IFNULL(u.name, '') AS [Kasir]
        FROM sales s
        LEFT JOIN customers c ON c.id = s.customer_id
        LEFT JOIN users u ON u.id = s.created_by
        WHERE s.sale_date >= @a AND s.sale_date <= @b
        ORDER BY s.sale_date";

    public const string SqlSheetItems = @"
        SELECT s.invoice_no AS [No. Nota], s.sale_date AS [Tanggal], si.item_name AS [Barang / Jasa],
               CASE si.item_type WHEN 'PRODUCT' THEN 'Barang' ELSE 'Jasa' END AS [Jenis],
               si.quantity AS [Jumlah], si.unit_name AS [Satuan], si.unit_price AS [Harga],
               si.line_total AS [Subtotal], si.unit_cost * si.quantity AS [HPP],
               si.line_total - si.unit_cost * si.quantity AS [Laba]
        FROM sale_items si JOIN sales s ON s.id = si.sale_id
        WHERE s.status = 'SELESAI' AND s.sale_date >= @a AND s.sale_date <= @b
        ORDER BY s.sale_date, s.id, si.id";

    public const string SqlSheetDaily = @"
        SELECT d AS [Tanggal], COUNT(*) AS [Jumlah Nota], SUM(total) AS [Omzet], SUM(hpp) AS [HPP], SUM(total) - SUM(hpp) AS [Laba Kotor]
        FROM (SELECT substr(s.sale_date, 1, 10) AS d, s.total AS total,
                     IFNULL((SELECT SUM(si.unit_cost * si.quantity) FROM sale_items si WHERE si.sale_id = s.id), 0) AS hpp
              FROM sales s WHERE s.status = 'SELESAI' AND s.sale_date >= @a AND s.sale_date <= @b)
        GROUP BY d ORDER BY d";

    public const string SqlSheetProfitByItem = @"
        SELECT si.item_name AS [Barang / Jasa],
               CASE si.item_type WHEN 'PRODUCT' THEN 'Barang' ELSE 'Jasa' END AS [Jenis],
               si.unit_name AS [Satuan], SUM(si.quantity) AS [Jumlah Terjual], SUM(si.line_total) AS [Omzet],
               SUM(si.unit_cost * si.quantity) AS [HPP], SUM(si.line_total - si.unit_cost * si.quantity) AS [Laba Kotor]
        FROM sale_items si JOIN sales s ON s.id = si.sale_id
        WHERE s.status = 'SELESAI' AND s.sale_date >= @a AND s.sale_date <= @b
        GROUP BY si.item_name, si.item_type, si.unit_name
        ORDER BY SUM(si.line_total - si.unit_cost * si.quantity) DESC";

    public const string SqlSheetStock = @"
        SELECT p.sku AS [Kode], p.name AS [Nama Barang], IFNULL(c.name, '') AS [Kategori],
               p.stock AS [Stok], p.base_unit AS [Satuan], p.min_stock AS [Stok Minimum],
               p.avg_cost AS [HPP Rata-rata], p.stock * p.avg_cost AS [Nilai Persediaan], p.sell_price AS [Harga Jual],
               CASE WHEN p.min_stock > 0 AND p.stock <= p.min_stock THEN 'MENIPIS' ELSE '' END AS [Peringatan]
        FROM products p LEFT JOIN categories c ON c.id = p.category_id
        WHERE p.is_active = 1 ORDER BY p.name";

    public const string SqlSheetPurchases = @"
        SELECT p.purchase_no AS [No. Pembelian], p.purchase_date AS [Tanggal], IFNULL(sp.name, '') AS [Pemasok],
               p.total AS [Total], IFNULL(p.note, '') AS [Catatan]
        FROM purchases p LEFT JOIN suppliers sp ON sp.id = p.supplier_id
        WHERE p.purchase_date >= @a AND p.purchase_date <= @b ORDER BY p.purchase_date";

    public const string SqlSheetExpenses = @"
        SELECT e.expense_date AS [Tanggal], e.category AS [Kategori], IFNULL(e.description, '') AS [Keterangan],
               e.amount AS [Jumlah], CASE e.from_cash WHEN 1 THEN 'Ya' ELSE 'Tidak' END AS [Dari Kas Laci],
               IFNULL(u.name, '') AS [Dicatat Oleh]
        FROM expenses e LEFT JOIN users u ON u.id = e.created_by
        WHERE e.expense_date >= @a AND e.expense_date <= @b ORDER BY e.expense_date";

    public const string SqlSheetReceivables = @"
        SELECT IFNULL(c.name, '(tanpa nama)') AS [Pelanggan], IFNULL(c.phone, '') AS [HP], s.invoice_no AS [No. Nota],
               s.sale_date AS [Tanggal], s.total AS [Total],
               IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.sale_id = s.id), 0) AS [Sudah Dibayar],
               s.total - IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.sale_id = s.id), 0) AS [Sisa]
        FROM sales s LEFT JOIN customers c ON c.id = s.customer_id
        WHERE s.status = 'SELESAI' AND s.payment_status <> 'LUNAS'
        ORDER BY c.name, s.sale_date";

    public const string SqlSheetOrders = @"
        SELECT o.order_no AS [No. Pesanan], o.created_at AS [Tanggal Terima], IFNULL(c.name, '') AS [Pelanggan],
               o.description AS [Pesanan], o.due_date AS [Janji Selesai], o.status AS [Status],
               o.estimate_total AS [Estimasi],
               IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.order_id = o.id), 0) AS [DP / Dibayar],
               CASE WHEN o.status IN ('DITERIMA', 'DIKERJAKAN', 'SELESAI')
                    THEN MAX(o.estimate_total - IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.order_id = o.id), 0), 0) ELSE 0 END AS [Sisa Bayar]
        FROM orders o LEFT JOIN customers c ON c.id = o.customer_id
        WHERE o.status IN ('DITERIMA', 'DIKERJAKAN', 'SELESAI') OR (o.created_at >= @a AND o.created_at <= @b)
        ORDER BY o.created_at";

    public const string SqlSheetCash = @"
        SELECT s.opened_at AS [Buka], s.closed_at AS [Tutup], IFNULL(u.name, '') AS [Dibuka Oleh],
               s.opening_cash AS [Kas Awal], s.expected_cash AS [Kas Seharusnya], s.counted_cash AS [Kas Dihitung],
               s.difference AS [Selisih], IFNULL(s.note, '') AS [Catatan]
        FROM cash_shifts s LEFT JOIN users u ON u.id = s.opened_by
        WHERE s.opened_at >= @a AND s.opened_at <= @b ORDER BY s.opened_at";

    public static ReportSummary Summary(DateTime from, DateTime to)
    {
        var p = new { a = Day.Start(from), b = Day.End(to) };
        using var conn = Database.Open();
        var r = new ReportSummary();

        var s = conn.QuerySingle(SqlSales, p);
        r.SaleCount = (int)(long)s.n;
        r.Subtotal = (long)s.subtotal;
        r.Discount = (long)s.discount;
        r.Revenue = (long)s.total;
        r.Cogs = conn.ExecuteScalar<long>(SqlCogs, p);

        var v = conn.QuerySingle(SqlVoid, p);
        r.VoidCount = (int)(long)v.n;
        r.VoidTotal = (long)v.total;

        r.OperatingExpenses = conn.ExecuteScalar<long>(SqlOperatingExpenses, p);
        r.StockPurchases = conn.ExecuteScalar<long>(SqlPurchases, p);
        r.ReceivablesOpen = conn.ExecuteScalar<long>(SqlReceivablesOpen);
        foreach (var row in conn.Query(SqlPaymentsByMethod, p))
            r.CashIn[(string)row.method] = (long)row.total;
        return r;
    }

    public static System.Data.DataTable Table(string sql, DateTime from, DateTime to)
    {
        using var conn = Database.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        if (sql.Contains("@a")) cmd.Parameters.AddWithValue("@a", Day.Start(from));
        if (sql.Contains("@b")) cmd.Parameters.AddWithValue("@b", Day.End(to));
        using var reader = cmd.ExecuteReader();
        var dt = new System.Data.DataTable();
        dt.Load(reader);
        return dt;
    }
}
