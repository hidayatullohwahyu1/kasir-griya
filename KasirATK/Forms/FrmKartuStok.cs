using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Kartu stok: seluruh pergerakan satu barang beserta saldo setelah tiap pergerakan.</summary>
public class FrmKartuStok : ThemedForm
{
    private readonly TextBox _txtSearch = new() { PlaceholderText = "Ketik nama / kode barang lalu Enter", Width = 300 };
    private readonly Label _lblProduct = new() { AutoSize = true, Font = new Font("Segoe UI", 11, FontStyle.Bold), Margin = new Padding(12, 6, 3, 0) };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, BackgroundColor = Theme.Card
    };

    public FrmKartuStok()
    {
        Text = "Kartu Stok";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 560);
        KeyPreview = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 8, 8, 0) };
        top.Controls.Add(_txtSearch);
        top.Controls.Add(_lblProduct);

        Col("Waktu", "MovedAt", 150);
        Col("Jenis", "TypeLabel", 110);
        Col("Perubahan", "QtyChange", 90, "+#,##0;-#,##0;0", true);
        Col("Saldo", "Saldo", 90, "N0", true);
        Col("Keterangan", "Note", 280);
        Col("Oleh", "UserName", 100);

        Controls.Add(_grid);
        Controls.Add(top);
        _grid.BringToFront();

        _txtSearch.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { Search(); e.Handled = true; e.SuppressKeyPress = true; } };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Shown += (_, _) => _txtSearch.Focus();
    }

    private void Col(string header, string prop, int width, string? format = null, bool right = false)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = width };
        if (format != null) c.DefaultCellStyle.Format = format;
        if (right) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns.Add(c);
    }

    private void Search()
    {
        var q = _txtSearch.Text.Trim();
        if (q.Length == 0) return;
        var results = ProductService.Search(q, true);
        if (results.Count == 0) { _lblProduct.Text = "Tidak ditemukan."; return; }

        Product? p = results.Count == 1 ? results[0] : null;
        if (p == null)
        {
            using var dlg = new FrmPilihItem("Pilih barang",
                results.Select(x => ($"{x.Name}   [{x.Sku}]   stok {x.Stock} {x.BaseUnit}", (object)x)));
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            p = dlg.SelectedTag as Product;
        }
        if (p == null) return;

        _lblProduct.Text = $"{p.Name}  |  stok sekarang {p.Stock:N0} {p.BaseUnit}";
        _grid.DataSource = new BindingList<MoveRow>(StockService.GetCard(p.Id));
    }
}
