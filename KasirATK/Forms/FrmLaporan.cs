using KasirATK.UI;
using System.Data;
using System.Diagnostics;
using KasirATK.Helpers;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Laporan ringkas di layar + ekspor Excel lengkap (11 sheet). Hanya Pemilik.</summary>
public class FrmLaporan : ThemedForm
{
    private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly Button _btnToday = new() { Text = "Hari ini", AutoSize = true };
    private readonly Button _btnMonth = new() { Text = "Bulan ini", AutoSize = true };
    private readonly Button _btnLastMonth = new() { Text = "Bulan lalu", AutoSize = true };
    private readonly Button _btnExport = new() { Text = "Ekspor Excel", AutoSize = true, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
    private readonly Label _lblSummary = new() { Dock = DockStyle.Left, Width = 430, Font = new Font("Consolas", 10.5f), Padding = new Padding(10) };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false,
        BackgroundColor = Theme.Card, SelectionMode = DataGridViewSelectionMode.FullRowSelect
    };

    public FrmLaporan()
    {
        Text = "Laporan";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1040, 560);
        KeyPreview = true;

        _dtFrom.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        _dtTo.Value = DateTime.Today;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 6, 8, 0) };
        top.Controls.AddRange(new Control[]
        {
            new Label { Text = "Dari", AutoSize = true, Margin = new Padding(3, 8, 3, 0) }, _dtFrom,
            new Label { Text = "sampai", AutoSize = true, Margin = new Padding(3, 8, 3, 0) }, _dtTo,
            _btnToday, _btnMonth, _btnLastMonth, _btnExport
        });

        Controls.Add(_grid);
        Controls.Add(_lblSummary);
        Controls.Add(top);
        _grid.BringToFront();

        _dtFrom.ValueChanged += (_, _) => Reload();
        _dtTo.ValueChanged += (_, _) => Reload();
        _btnToday.Click += (_, _) => SetRange(DateTime.Today, DateTime.Today);
        _btnMonth.Click += (_, _) => SetRange(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today);
        _btnLastMonth.Click += (_, _) =>
        {
            var first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1);
            SetRange(first, first.AddMonths(1).AddDays(-1));
        };
        _btnExport.Click += (_, _) => Export();
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Reload();
    }

    private void SetRange(DateTime from, DateTime to)
    {
        _dtFrom.Value = from;      // dua perubahan -> dua kali Reload, tidak masalah (cepat)
        _dtTo.Value = to;
        Reload();
    }

    private void Reload()
    {
        if (_dtFrom.Value.Date > _dtTo.Value.Date) { _lblSummary.Text = "Tanggal awal melewati tanggal akhir."; return; }
        try
        {
            var from = _dtFrom.Value.Date; var to = _dtTo.Value.Date;
            var r = ReportService.Summary(from, to);
            string M(long v) => CurrencyHelper.Format(v).PadLeft(18);
            var lines = new List<string>
            {
                $"Transaksi (tanpa VOID) : {r.SaleCount,6}",
                $"Omzet                  {M(r.Revenue)}",
                $"HPP                    {M(r.Cogs)}",
                $"Laba kotor             {M(r.GrossProfit)}",
                $"Biaya operasional      {M(r.OperatingExpenses)}",
                $"LABA BERSIH (estimasi) {M(r.NetProfit)}",
                "",
                "Uang masuk per metode:"
            };
            foreach (var kv in r.CashIn) lines.Add($"  {kv.Key,-10}         {M(kv.Value)}");
            lines.Add($"  Total diterima       {M(r.TotalReceived)}");
            lines.Add("");
            lines.Add($"Diskon diberikan       {M(r.Discount)}");
            lines.Add($"Nota VOID              {r.VoidCount,6} ({CurrencyHelper.Format(r.VoidTotal)})");
            lines.Add($"Beli stok (info)       {M(r.StockPurchases)}");
            lines.Add($"Piutang belum lunas    {M(r.ReceivablesOpen)}");
            _lblSummary.Text = string.Join("\n", lines);

            _grid.DataSource = ReportService.Table(ReportService.SqlSheetDaily, from, to);
            foreach (DataGridViewColumn c in _grid.Columns)
                if (c.HeaderText != "Tanggal") { c.DefaultCellStyle.Format = "N0"; c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; }
        }
        catch (Exception ex) { _lblSummary.Text = "Gagal memuat laporan:\n" + ex.Message; }
    }

    private void Export()
    {
        var from = _dtFrom.Value.Date; var to = _dtTo.Value.Date;
        if (from > to) { MessageBox.Show("Tanggal awal melewati tanggal akhir.", "Laporan"); return; }

        using var dlg = new SaveFileDialog
        {
            Filter = "Excel (*.xlsx)|*.xlsx", FileName = ExcelExporter.DefaultFileName(from, to),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            Cursor = Cursors.WaitCursor;
            ExcelExporter.Export(dlg.FileName, from, to);
            Cursor = Cursors.Default;
            if (MessageBox.Show("Laporan tersimpan:\n" + dlg.FileName + "\n\nBuka sekarang?", "Ekspor Excel",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
        }
        catch (IOException)
        {
            Cursor = Cursors.Default;
            MessageBox.Show("Berkas tidak bisa ditulis. Jika berkas yang sama sedang terbuka di Excel, tutup dulu lalu coba lagi.", "Ekspor Excel",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            MessageBox.Show("Ekspor gagal:\n" + ex.Message, "Ekspor Excel", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
