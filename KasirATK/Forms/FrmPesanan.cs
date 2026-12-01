using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Daftar pesanan: terima, maju status, ambil &amp; bayar (lewat Kasir), batalkan.</summary>
public class FrmPesanan : ThemedForm
{
    private readonly ComboBox _cmbFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    private readonly TextBox _txtSearch = new() { PlaceholderText = "No. pesanan / pelanggan / isi", Width = 240 };
    private readonly Button _btnNew = new() { Text = "Pesanan baru (F2)", AutoSize = true };
    private readonly Button _btnAdvance = new() { Text = "Maju status", AutoSize = true };
    private readonly Button _btnPickup = new() { Text = "Ambil && bayar", AutoSize = true };
    private readonly Button _btnCancel = new() { Text = "Batalkan pesanan", AutoSize = true };
    private readonly Label _lblStatus = new() { Dock = DockStyle.Bottom, Height = 26, Padding = new Padding(8, 5, 0, 0) };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, BackgroundColor = Theme.Card
    };
    private BindingList<OrderRow> _items = new();
    private static readonly string[] FilterKeys = { "AKTIF", "DITERIMA", "DIKERJAKAN", "SELESAI", "DIAMBIL", "BATAL", "SEMUA" };

    public FrmPesanan()
    {
        Text = "Pesanan";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1180, 560);
        KeyPreview = true;

        _cmbFilter.Items.AddRange(new object[] { "Belum diambil", "Diterima", "Dikerjakan", "Selesai", "Diambil", "Batal", "Semua" });
        _cmbFilter.SelectedIndex = 0;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 8, 0) };
        top.Controls.AddRange(new Control[] { _cmbFilter, _txtSearch, _btnNew, _btnAdvance, _btnPickup, _btnCancel });

        AddCol("No. pesanan", "OrderNo", 130);
        AddCol("Pelanggan", "CustomerName", 150);
        AddCol("HP", "Phone", 100);
        AddCol("Pesanan", "Description", 260);
        AddCol("Janji", "DueDate", 90);
        AddCol("Status", "StatusLabel", 130);
        AddCol("Estimasi", "EstimateTotal", 90, "N0", true);
        AddCol("DP", "DpPaid", 90, "N0", true);
        AddCol("Sisa", "Remaining", 90, "N0", true);

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(_lblStatus);
        _grid.BringToFront();

        _cmbFilter.SelectedIndexChanged += (_, _) => Reload();
        _txtSearch.TextChanged += (_, _) => Reload();
        _btnNew.Click += (_, _) => NewOrder();
        _btnAdvance.Click += (_, _) => Advance();
        _btnPickup.Click += (_, _) => Pickup();
        _btnCancel.Click += (_, _) => CancelOrder();
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _items.Count) return;
            var o = _items[e.RowIndex];
            var row = _grid.Rows[e.RowIndex];
            if (o.IsActive && IsOverdue(o)) row.DefaultCellStyle.BackColor = Theme.RowBad;
            else if (o.Status == "SELESAI") row.DefaultCellStyle.BackColor = Theme.RowGood;
            else if (!o.IsActive) row.DefaultCellStyle.ForeColor = Theme.Disabled;
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F2) { NewOrder(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) Close();
        };
        Reload();
    }

    private static bool IsOverdue(OrderRow o) =>
        !string.IsNullOrEmpty(o.DueDate) && string.CompareOrdinal(o.DueDate, DateTime.Today.ToString("yyyy-MM-dd")) < 0;

    private OrderRow? Selected => _grid.CurrentRow?.DataBoundItem as OrderRow;

    private void AddCol(string header, string prop, int width, string? format = null, bool right = false)
    {
        var col = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = width, Name = prop };
        if (format != null) col.DefaultCellStyle.Format = format;
        if (right) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns.Add(col);
    }

    private void Reload()
    {
        var filter = FilterKeys[Math.Max(_cmbFilter.SelectedIndex, 0)];
        _items = new BindingList<OrderRow>(OrderService.List(filter, _txtSearch.Text));
        _grid.DataSource = _items;
        var (count, overdue) = OrderService.ActiveSummary();
        _lblStatus.Text = $"Pesanan belum diambil: {count}" + (overdue > 0 ? $"   |   TERLAMBAT: {overdue} (baris merah muda)" : "");
    }

    private void NewOrder()
    {
        using var dlg = new FrmPesananBaru();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        MessageBox.Show("Pesanan tersimpan: " + dlg.CreatedOrderNo, "Pesanan", MessageBoxButtons.OK, MessageBoxIcon.Information);
        Reload();
    }

    private void Advance()
    {
        var o = Selected;
        if (o == null) return;
        try { OrderService.Advance(o.Id); Reload(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Pesanan", MessageBoxButtons.OK, MessageBoxIcon.Information); }
    }

    private void Pickup()
    {
        var o = Selected;
        if (o == null) return;
        if (!o.IsActive) { MessageBox.Show("Pesanan ini sudah diambil atau dibatalkan.", "Pesanan"); return; }
        if (o.Status != "SELESAI" &&
            MessageBox.Show("Status pesanan belum \"Selesai\". Tetap diambil sekarang?", "Pesanan",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        using var kasir = new FrmKasir(o);
        kasir.ShowDialog(this);
        Reload();
    }

    private void CancelOrder()
    {
        var o = Selected;
        if (o == null) return;
        if (!o.IsActive) { MessageBox.Show("Pesanan ini sudah diambil atau dibatalkan.", "Pesanan"); return; }

        var msg = $"Batalkan pesanan {o.OrderNo} ({o.CustomerName})?";
        if (o.DpPaid > 0) msg += $"\n\nDP {CurrencyHelper.Format(o.DpPaid)} akan dicatat DIKEMBALIKAN. Serahkan uang itu kepada pelanggan.";
        if (MessageBox.Show(msg, "Batalkan pesanan", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            var refund = OrderService.Cancel(o.Id, AuthService.CurrentUser!.Id);
            if (refund > 0) MessageBox.Show($"Kembalikan DP {CurrencyHelper.Format(refund)} kepada pelanggan.", "Pesanan dibatalkan");
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Pesanan", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
