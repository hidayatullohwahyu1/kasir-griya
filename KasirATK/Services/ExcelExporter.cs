using System.Data;
using ClosedXML.Excel;

namespace KasirATK.Services;

/// <summary>Ekspor laporan ke Excel (11 sheet). Angka rupiah bertipe angka, tanggal bertipe tanggal.</summary>
public static class ExcelExporter
{
    private const string MoneyFormat = "#,##0";
    private const string DateTimeFormat = "dd/mm/yyyy hh:mm";
    private const string DateFormat = "dd/mm/yyyy";

    // Kolom yang dianggap rupiah / jumlah (angka dengan pemisah ribuan).
    private static readonly HashSet<string> NumberCols = new(StringComparer.OrdinalIgnoreCase)
    {
        "Subtotal", "Diskon", "Total", "Dibayar", "Sisa", "Harga", "HPP", "Laba", "Omzet", "Laba Kotor",
        "Jumlah", "Jumlah Nota", "Jumlah Terjual", "Stok", "Stok Minimum", "HPP Rata-rata", "Nilai Persediaan",
        "Harga Jual", "Sudah Dibayar", "Estimasi", "DP / Dibayar", "Sisa Bayar", "Kas Awal", "Kas Seharusnya",
        "Kas Dihitung", "Selisih"
    };

    // Kolom tanggal (teks "yyyy-MM-dd HH:mm:ss" atau "yyyy-MM-dd" di database).
    private static readonly HashSet<string> DateCols = new(StringComparer.OrdinalIgnoreCase)
    {
        "Tanggal", "Tanggal Terima", "Janji Selesai", "Buka", "Tutup"
    };

    public static string DefaultFileName(DateTime from, DateTime to) =>
        $"Laporan_Lengkap_{from:yyyy-MM-dd}_{to:yyyy-MM-dd}.xlsx";

    public static void Export(string path, DateTime from, DateTime to)
    {
        using var wb = new XLWorkbook();
        AddSummary(wb, from, to);
        AddTable(wb, "Penjualan", ReportService.SqlSheetSales, from, to);
        AddTable(wb, "Detail Item", ReportService.SqlSheetItems, from, to);
        AddTable(wb, "Penjualan per Hari", ReportService.SqlSheetDaily, from, to);
        AddTable(wb, "Laba per Barang-Jasa", ReportService.SqlSheetProfitByItem, from, to);
        AddTable(wb, "Stok", ReportService.SqlSheetStock, from, to);
        AddTable(wb, "Pembelian", ReportService.SqlSheetPurchases, from, to);
        AddTable(wb, "Pengeluaran", ReportService.SqlSheetExpenses, from, to);
        AddTable(wb, "Piutang", ReportService.SqlSheetReceivables, from, to);
        AddTable(wb, "Pesanan", ReportService.SqlSheetOrders, from, to);
        AddTable(wb, "Kas Harian", ReportService.SqlSheetCash, from, to);
        wb.SaveAs(path);
    }

    private static void AddSummary(XLWorkbook wb, DateTime from, DateTime to)
    {
        var r = ReportService.Summary(from, to);
        var ws = wb.Worksheets.Add("Ringkasan");
        ws.Cell(1, 1).Value = "LAPORAN TOKO ATK & FOTOKOPI";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Value = $"Periode: {from:dd/MM/yyyy} s/d {to:dd/MM/yyyy}";
        ws.Cell(3, 1).Value = $"Dicetak: {DateTime.Now:dd/MM/yyyy HH:mm}";

        int row = 5;
        void Head(string t) { ws.Cell(row, 1).Value = t; ws.Range(row, 1, row, 2).Style.Font.Bold = true; ws.Range(row, 1, row, 2).Style.Fill.BackgroundColor = XLColor.LightGray; row++; }
        void Line(string label, long value, bool bold = false)
        {
            ws.Cell(row, 1).Value = label;
            ws.Cell(row, 2).Value = value;
            ws.Cell(row, 2).Style.NumberFormat.Format = MoneyFormat;
            if (bold) ws.Range(row, 1, row, 2).Style.Font.Bold = true;
            row++;
        }

        Head("LABA RUGI (estimasi)");
        Line("Jumlah transaksi (tanpa VOID)", r.SaleCount);
        Line("Omzet (total nota)", r.Revenue, true);
        Line("HPP (modal barang/bahan terjual)", r.Cogs);
        Line("Laba kotor", r.GrossProfit, true);
        Line("Biaya operasional", r.OperatingExpenses);
        Line("Laba bersih estimasi", r.NetProfit, true);
        row++;
        Head("UANG MASUK PER METODE BAYAR (termasuk DP & cicilan, sudah dikurangi pengembalian)");
        foreach (var kv in r.CashIn) Line(kv.Key, kv.Value);
        Line("Total diterima", r.TotalReceived, true);
        row++;
        Head("INFORMASI LAIN");
        Line("Diskon yang diberikan", r.Discount);
        Line("Nota VOID (jumlah)", r.VoidCount);
        Line("Nota VOID (nilai, tidak masuk omzet)", r.VoidTotal);
        Line("Pembelian stok pada periode (bukan biaya; dicatat lewat HPP)", r.StockPurchases);
        Line("Piutang yang belum lunas saat ini", r.ReceivablesOpen);
        row++;
        ws.Cell(row, 1).Value = "Catatan: HPP barang memakai HPP rata-rata saat dijual; HPP jasa memakai estimasi biaya per unit. Item manual dianggap HPP 0.";
        ws.Cell(row, 1).Style.Font.Italic = true;

        ws.Column(1).Width = 62;
        ws.Column(2).Width = 18;
    }

    private static void AddTable(XLWorkbook wb, string name, string sql, DateTime from, DateTime to)
    {
        var dt = ReportService.Table(sql, from, to);
        var ws = wb.Worksheets.Add(name);

        for (int c = 0; c < dt.Columns.Count; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = dt.Columns[c].ColumnName;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        for (int r = 0; r < dt.Rows.Count; r++)
        {
            for (int c = 0; c < dt.Columns.Count; c++)
            {
                var col = dt.Columns[c].ColumnName;
                var v = dt.Rows[r][c];
                var cell = ws.Cell(r + 2, c + 1);
                if (v is DBNull) continue;

                if (DateCols.Contains(col) && v is string ds && DateTime.TryParse(ds, out var dtv))
                {
                    cell.Value = dtv;
                    cell.Style.DateFormat.Format = ds.Length > 10 ? DateTimeFormat : DateFormat;
                }
                else if (v is long l)
                {
                    cell.Value = l;
                    if (NumberCols.Contains(col)) cell.Style.NumberFormat.Format = MoneyFormat;
                }
                else if (v is int i) { cell.Value = i; }
                else if (v is double d) { cell.Value = d; cell.Style.NumberFormat.Format = MoneyFormat; }
                else cell.Value = v.ToString();
            }
        }

        ws.SheetView.FreezeRows(1);
        if (dt.Rows.Count > 0) ws.RangeUsed()?.SetAutoFilter();
        ws.Columns().AdjustToContents(1, Math.Min(dt.Rows.Count + 1, 200));
        if (dt.Rows.Count == 0)
        {
            ws.Cell(2, 1).Value = "(tidak ada data pada periode ini)";
            ws.Cell(2, 1).Style.Font.Italic = true;
        }
    }
}
