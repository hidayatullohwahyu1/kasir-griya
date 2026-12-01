using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Riwayat transaksi: cari berdasarkan tanggal dan nomor nota; Pemilik dapat membatalkan (VOID).</summary>
public class FrmRiwayat : ThemedForm
{
    private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly TextBox _txtInvoice = new() { PlaceholderText = "No. nota / pelanggan", Width = 160 };
    private readonly Button _btnPrint = new() { Text = "Cetak ulang (F11)", AutoSize = true };
    private readonly Button _btnVoid = new() { Text = "Batalkan nota (VOID)", AutoSize = true };
    private readonly Label _lblSummary = new() { Dock = DockStyle.Bottom, Height = 28, Padding = new Padding(8, 6, 0, 0), Font = new Font("Segoe UI", 10, FontStyle.Bold) };
    private readonly DataGridView _grid = Make();
    private readonly DataGridView _detail = Make();
    private BindingList<SaleRow> _sales = new();
    private readonly bool _isOwner = AuthService.CurrentUser?.IsOwner == true;

    private static DataGridView Make() => new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, BackgroundColor = Theme.Card
    };

    public FrmRiwayat()
    {
        Text = "Riwayat Transaksi";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(960, 600);
        KeyPreview = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 8, 8, 0) };
        top.Controls.Add(new Label { Text = "Dari", AutoSize = true, Margin = new Padding(3, 6, 3, 0) });
        top.Controls.Add(_dtFrom);
        top.Controls.Add(new Label { Text = "sampai", AutoSize = true, Margin = new Padding(3, 6, 3, 0) });
        top.Controls.Add(_dtTo);
        top.Controls.Add(_txtInvoice);
        top.Controls.Add(_btnPrint);
        top.Controls.Add(_btnVoid);
        _btnVoid.Visible = _isOwner;

        Col(_grid, "Nota", "InvoiceNo", 150);
        Col(_grid, "Waktu", "SaleDate", 140);
        Col(_grid, "Pelanggan", "CustomerName", 120);
        Col(_grid, "Total", "Total", 100, "N0", true);
        Col(_grid, "Diskon", "Discount", 80, "N0", true);
        Col(_grid, "Sisa", "Remaining", 80, "N0", true);
        Col(_grid, "Bayar", "PaymentStatus", 80);
        Col(_grid, "Status", "Status", 70);
        Col(_grid, "Kasir", "CashierName", 110);
        Col(_grid, "Alasan void", "VoidReason", 200);

        Col(_detail, "Item", "ItemName", 320);
        Col(_detail, "Jumlah", "Quantity", 70, "N0", true);
        Col(_detail, "Satuan", "UnitName", 80);
        Col(_detail, "Harga", "UnitPrice", 100, "N0", true);
        Col(_detail, "Subtotal", "LineTotal", 110, "N0", true);

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        split.Panel1.Controls.Add(_grid);
        split.Panel2.Controls.Add(_detail);

        Controls.Add(split);
        Controls.Add(top);
        Controls.Add(_lblSummary);
        split.BringToFront();

        _dtFrom.Value = DateTime.Today;
        _dtTo.Value = DateTime.Today;
        _dtFrom.ValueChanged += (_, _) => Reload();
        _dtTo.ValueChanged += (_, _) => Reload();
        _txtInvoice.TextChanged += (_, _) => Reload();
        _grid.SelectionChanged += (_, _) => ShowDetail();
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0 && _grid.Rows[e.RowIndex].DataBoundItem is SaleRow s && s.Status == "VOID")
                _grid.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Theme.Disabled;
        };
        _btnVoid.Click += (_, _) => VoidSelected();
        _btnPrint.Click += (_, _) => PrintSelected();
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.KeyCode == Keys.F11) { PrintSelected(); e.Handled = true; }
        };
        Shown += (_, _) =>
        {
            split.SplitterDistance = Math.Max(120, split.Height / 2);   // diatur setelah form punya ukuran
            Reload();
        };
    }

    private static void Col(DataGridView g, string header, string prop, int width, string? format = null, bool right = false)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = width };
        if (format != null) c.DefaultCellStyle.Format = format;
        if (right) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        g.Columns.Add(c);
    }

    private SaleRow? Selected => _grid.CurrentRow?.DataBoundItem as SaleRow;

    private void Reload()
    {
        var keep = Selected?.Id;
        _sales = new BindingList<SaleRow>(SalesService.ListSales(_dtFrom.Value.Date, _dtTo.Value.Date, _txtInvoice.Text));
        _grid.DataSource = _sales;
        if (keep.HasValue)
            foreach (DataGridViewRow r in _grid.Rows)
                if (r.DataBoundItem is SaleRow s && s.Id == keep) { _grid.CurrentCell = r.Cells[0]; break; }

        var ok = _sales.Where(s => s.Status == "SELESAI").ToList();
        var voided = _sales.Count - ok.Count;
        _lblSummary.Text = $"{ok.Count} transaksi  |  Omzet {CurrencyHelper.Format(ok.Sum(s => s.Total))}" +
                           (voided > 0 ? $"  |  {voided} dibatalkan (tidak dihitung)" : "");
        ShowDetail();
    }

    private void ShowDetail()
    {
        _detail.DataSource = Selected == null ? null : SalesService.GetItems(Selected.Id);
    }

    private void PrintSelected()
    {
        if (Selected == null) return;
        using var dlg = new FrmStruk(Selected.Id);
        dlg.ShowDialog(this);
    }

    private void VoidSelected()
    {
        var s = Selected;
        if (s == null) return;
        if (s.Status != "SELESAI") { MessageBox.Show("Nota ini sudah dibatalkan.", "VOID"); return; }

        var reason = InputBox.Show(this, "Batalkan nota", $"Alasan membatalkan {s.InvoiceNo} ({CurrencyHelper.Format(s.Total)}):");
        if (string.IsNullOrWhiteSpace(reason)) return;
        if (MessageBox.Show($"Batalkan {s.InvoiceNo}?\nStok akan dikembalikan. Tindakan ini tidak bisa dibatalkan.",
                "Konfirmasi VOID", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

        try
        {
            SalesService.Void(s.Id, reason, AuthService.CurrentUser!.Id);
            Reload();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "VOID gagal", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
