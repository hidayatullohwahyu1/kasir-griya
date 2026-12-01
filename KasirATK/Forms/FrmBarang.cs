using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Data;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Daftar barang: cari, tambah, ubah, nonaktifkan. Kasir hanya bisa melihat.</summary>
public class FrmBarang : ThemedForm
{
    private readonly TextBox _txtSearch = new() { PlaceholderText = "Cari nama / kode / barcode (Ctrl+F)", Width = 280 };
    private readonly CheckBox _chkAll = new() { Text = "Tampilkan nonaktif", AutoSize = true, Margin = new Padding(12, 8, 3, 3) };
    private readonly Button _btnAdd = new() { Text = "Tambah (F2)", AutoSize = true };
    private readonly Button _btnEdit = new() { Text = "Ubah (Enter)", AutoSize = true };
    private readonly Button _btnToggle = new() { Text = "Nonaktifkan / Aktifkan", AutoSize = true };
    private readonly Button _btnImport = new() { Text = "Impor Excel", AutoSize = true };
    private readonly Button _btnTemplate = new() { Text = "Template Excel", AutoSize = true };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, AllowUserToResizeRows = false, BackgroundColor = Theme.Card
    };
    private readonly Label _lblStatus = new() { Dock = DockStyle.Bottom, Height = 24, Padding = new Padding(8, 4, 0, 0) };
    private BindingList<Product> _items = new();
    private readonly bool _isOwner = AuthService.CurrentUser?.IsOwner == true;

    public FrmBarang()
    {
        Text = "Data Barang";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1160, 560);
        KeyPreview = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 8, 0) };
        top.Controls.AddRange(new Control[] { _txtSearch, _chkAll, _btnAdd, _btnEdit, _btnToggle, _btnImport, _btnTemplate });

        AddCol("Kode", "Sku", 90);
        AddCol("Nama barang", "Name", 260);
        AddCol("Kategori", "CategoryName", 140);
        AddCol("Stok", "Stock", 70, "N0", true);
        AddCol("Satuan", "BaseUnit", 70);
        AddCol("Min", "MinStock", 55, "N0", true);
        AddCol("Harga jual", "SellPrice", 90, "N0", true);
        AddCol("HPP rata-rata", "AvgCost", 100, "N0", true);
        AddCol("Aktif", "IsActive", 50);

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(_lblStatus);
        _grid.BringToFront();

        _txtSearch.TextChanged += (_, _) => Reload();
        _chkAll.CheckedChanged += (_, _) => Reload();
        _btnAdd.Click += (_, _) => AddNew();
        _btnEdit.Click += (_, _) => EditSelected();
        _btnToggle.Click += (_, _) => ToggleSelected();
        _btnImport.Click += (_, _) => ImportExcel();
        _btnTemplate.Click += (_, _) => MakeTemplate();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditSelected(); };
        _grid.CellFormatting += GridCellFormatting;

        if (!_isOwner)
        {
            _btnAdd.Visible = _btnEdit.Visible = _btnToggle.Visible = _btnImport.Visible = _btnTemplate.Visible = false;
            _lblStatus.Text = "Mode lihat saja (hanya Pemilik yang dapat mengubah data barang).";
        }

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F2 && _isOwner) { AddNew(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.F) { _txtSearch.Focus(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter && _grid.Focused && _isOwner) { EditSelected(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) { Close(); }
        };

        Shown += (_, _) => { Reload(); _txtSearch.Focus(); };
    }

    private void AddCol(string header, string prop, int width, string? format = null, bool right = false)
    {
        DataGridViewColumn col = prop == "IsActive" ? new DataGridViewCheckBoxColumn() : new DataGridViewTextBoxColumn();
        col.HeaderText = header;
        col.DataPropertyName = prop;
        col.Width = width;
        if (format != null) col.DefaultCellStyle.Format = format;
        if (right) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns.Add(col);
    }

    private void GridCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0) return;
        if (_grid.Rows[e.RowIndex].DataBoundItem is not Product p) return;
        var row = _grid.Rows[e.RowIndex];
        if (!p.IsActive) row.DefaultCellStyle.ForeColor = Theme.Disabled;
        else if (p.MinStock > 0 && p.Stock <= p.MinStock) row.DefaultCellStyle.BackColor = Theme.RowBad;
        else row.DefaultCellStyle.BackColor = Theme.Card;
    }

    private Product? Selected => _grid.CurrentRow?.DataBoundItem as Product;

    private void Reload()
    {
        var keepId = Selected?.Id;
        _items = new BindingList<Product>(ProductService.Search(_txtSearch.Text, _chkAll.Checked));
        _grid.DataSource = _items;

        if (keepId.HasValue)
            foreach (DataGridViewRow r in _grid.Rows)
                if (r.DataBoundItem is Product p && p.Id == keepId) { _grid.CurrentCell = r.Cells[1]; break; }

        if (_isOwner)
        {
            var low = _items.Count(p => p.IsActive && p.MinStock > 0 && p.Stock <= p.MinStock);
            _lblStatus.Text = $"{_items.Count} barang" + (low > 0 ? $"  |  {low} stok menipis (baris merah muda)" : "");
        }
    }

    private void AddNew()
    {
        using var dlg = new FrmBarangEdit(null);
        if (dlg.ShowDialog(this) == DialogResult.OK) Reload();
    }

    private void EditSelected()
    {
        if (Selected == null) return;
        using var dlg = new FrmBarangEdit(Selected);
        if (dlg.ShowDialog(this) == DialogResult.OK) Reload();
    }

    private void MakeTemplate()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "Simpan template Excel", Filter = "Excel (*.xlsx)|*.xlsx", FileName = "Template_Impor_Barang.xlsx"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            ImportService.CreateTemplate(dlg.FileName);
            MessageBox.Show("Template dibuat. Buka di Excel, hapus 2 baris contoh, isi barang Anda, simpan, lalu klik Impor Excel.",
                "Template", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Gagal membuat template (tutup file jika sedang terbuka di Excel):\n" + ex.Message, "Template");
        }
    }

    private void ImportExcel()
    {
        using var dlg = new OpenFileDialog { Title = "Pilih file Excel barang", Filter = "Excel (*.xlsx)|*.xlsx" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            Database.BackupNow("sebelum-impor");      // jaga-jaga
            var r = ImportService.Import(dlg.FileName, AuthService.CurrentUser!.Id);
            Reload();

            var msg = $"{r.Added} barang berhasil diimpor.";
            if (r.Skipped.Count > 0)
                msg += $"\n\n{r.Skipped.Count} baris dilewati:\n" + string.Join("\n", r.Skipped.Take(15)) +
                       (r.Skipped.Count > 15 ? "\n..." : "");
            MessageBox.Show(msg, "Impor selesai", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Impor GAGAL (tidak ada data yang masuk). Pastikan file .xlsx tidak sedang terbuka di Excel.\n\n" + ex.Message,
                "Impor", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ToggleSelected()
    {
        var p = Selected;
        if (p == null) return;
        var action = p.IsActive ? "menonaktifkan" : "mengaktifkan";
        if (MessageBox.Show($"Yakin {action} \"{p.Name}\"?", "Konfirmasi",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        ProductService.SetActive(p.Id, !p.IsActive);
        Reload();
    }
}
