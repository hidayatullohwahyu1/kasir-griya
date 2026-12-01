using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

public class FrmRiwayatPembelian : ThemedForm
{
    private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly TextBox _txtQuery = new() { PlaceholderText = "No. pembelian / pemasok", Width = 200 };
    private readonly Label _lblSummary = new() { Dock = DockStyle.Bottom, Height = 28, Padding = new Padding(8, 6, 0, 0), Font = new Font("Segoe UI", 10, FontStyle.Bold) };
    private readonly DataGridView _grid = Make();
    private readonly DataGridView _detail = Make();

    private static DataGridView Make() => new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, BackgroundColor = Theme.Card
    };

    public FrmRiwayatPembelian()
    {
        Text = "Riwayat Pembelian";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 560);
        KeyPreview = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 8, 8, 0) };
        top.Controls.Add(new Label { Text = "Dari", AutoSize = true, Margin = new Padding(3, 6, 3, 0) });
        top.Controls.Add(_dtFrom);
        top.Controls.Add(new Label { Text = "sampai", AutoSize = true, Margin = new Padding(3, 6, 3, 0) });
        top.Controls.Add(_dtTo);
        top.Controls.Add(_txtQuery);

        Col(_grid, "No. pembelian", "PurchaseNo", 140);
        Col(_grid, "Tanggal", "PurchaseDate", 140);
        Col(_grid, "Pemasok", "SupplierName", 160);
        Col(_grid, "Total", "Total", 110, "N0", true);
        Col(_grid, "Catatan", "Note", 200);
        Col(_grid, "Dicatat oleh", "UserName", 110);

        Col(_detail, "Barang", "ItemName", 320);
        Col(_detail, "Jumlah", "Quantity", 80, "N0", true);
        Col(_detail, "Satuan", "UnitName", 80);
        Col(_detail, "Harga beli", "UnitPrice", 110, "N0", true);
        Col(_detail, "Subtotal", "LineTotal", 110, "N0", true);

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        split.Panel1.Controls.Add(_grid);
        split.Panel2.Controls.Add(_detail);
        Controls.Add(split);
        Controls.Add(top);
        Controls.Add(_lblSummary);
        split.BringToFront();

        _dtFrom.Value = DateTime.Today.AddDays(-30);
        _dtTo.Value = DateTime.Today;
        _dtFrom.ValueChanged += (_, _) => Reload();
        _dtTo.ValueChanged += (_, _) => Reload();
        _txtQuery.TextChanged += (_, _) => Reload();
        _grid.SelectionChanged += (_, _) =>
            _detail.DataSource = (_grid.CurrentRow?.DataBoundItem as PurchaseRow) is { } p ? PurchaseService.GetItems(p.Id) : null;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Shown += (_, _) =>
        {
            split.SplitterDistance = Math.Max(120, split.Height / 2);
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

    private void Reload()
    {
        var list = new BindingList<PurchaseRow>(PurchaseService.List(_dtFrom.Value.Date, _dtTo.Value.Date, _txtQuery.Text));
        _grid.DataSource = list;
        _lblSummary.Text = $"{list.Count} pembelian  |  Total {CurrencyHelper.Format(list.Sum(p => p.Total))}";
    }
}
