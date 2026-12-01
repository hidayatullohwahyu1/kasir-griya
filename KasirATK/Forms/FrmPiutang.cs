using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Daftar nota yang belum lunas (piutang) dan penerimaan cicilan.</summary>
public class FrmPiutang : ThemedForm
{
    private readonly TextBox _txtSearch = new() { PlaceholderText = "Cari pelanggan / no. nota", Width = 260 };
    private readonly Button _btnPay = new() { Text = "Terima pembayaran (F9)", AutoSize = true };
    private readonly Label _lblStatus = new() { Dock = DockStyle.Bottom, Height = 30, Padding = new Padding(8, 6, 0, 0), Font = new Font("Segoe UI", 10, FontStyle.Bold) };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, BackgroundColor = Theme.Card
    };
    private BindingList<ReceivableRow> _items = new();

    public FrmPiutang()
    {
        Text = "Piutang pelanggan";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(960, 520);
        KeyPreview = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 8, 0) };
        top.Controls.AddRange(new Control[] { _txtSearch, _btnPay });

        AddCol("No. nota", "InvoiceNo", 150);
        AddCol("Tanggal", "SaleDate", 140);
        AddCol("Pelanggan", "CustomerName", 200);
        AddCol("HP", "Phone", 110);
        AddCol("Total nota", "Total", 100, "N0", true);
        AddCol("Sudah dibayar", "Paid", 110, "N0", true);
        AddCol("Sisa", "Remaining", 100, "N0", true);

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(_lblStatus);
        _grid.BringToFront();

        _txtSearch.TextChanged += (_, _) => Reload();
        _btnPay.Click += (_, _) => Receive();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Receive(); };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F9) { Receive(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) Close();
        };
        Reload();
    }

    private ReceivableRow? Selected => _grid.CurrentRow?.DataBoundItem as ReceivableRow;

    private void AddCol(string header, string prop, int width, string? format = null, bool right = false)
    {
        var col = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = width, Name = prop };
        if (format != null) col.DefaultCellStyle.Format = format;
        if (right) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns.Add(col);
    }

    private void Reload()
    {
        _items = new BindingList<ReceivableRow>(ReceivableService.ListOpen(_txtSearch.Text));
        _grid.DataSource = _items;
        _lblStatus.Text = $"Nota belum lunas: {_items.Count}     Total piutang (tampil): {CurrencyHelper.Format(_items.Sum(r => r.Remaining))}";
    }

    private void Receive()
    {
        var r = Selected;
        if (r == null) return;
        using var dlg = new FrmTerimaBayar(r.InvoiceNo, r.CustomerName, r.Remaining);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var rest = ReceivableService.AddPayment(r.SaleId, dlg.Method, dlg.Amount, AuthService.CurrentUser!.Id);
            MessageBox.Show(rest == 0 ? "Nota LUNAS." : $"Tersimpan. Sisa piutang {CurrencyHelper.Format(rest)}.",
                "Pembayaran", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Pembayaran", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        Reload();
    }
}
