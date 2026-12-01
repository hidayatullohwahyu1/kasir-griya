using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>
/// Penerimaan barang / pembelian stok. F2 cari barang | F5 satuan beli | F7 jumlah | Del hapus baris | F9 simpan.
/// Harga beli yang diisi dipakai menghitung HPP rata-rata tertimbang.
/// </summary>
public class FrmPembelian : ThemedForm
{
    private readonly BindingList<PurchaseLine> _lines = new();
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false,
        BackgroundColor = Theme.Card, Font = new Font("Segoe UI", 11)
    };
    private readonly ComboBox _cmbSupplier = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 220 };
    private readonly DateTimePicker _dtDate = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly TextBox _txtNote = new() { Width = 220, PlaceholderText = "Catatan (opsional)" };
    private readonly TextBox _txtSearch = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 12), PlaceholderText = "Cari barang yang dibeli lalu Enter (F2)" };
    private readonly Label _lblTotal = new() { AutoSize = true, Font = new Font("Segoe UI", 20, FontStyle.Bold), ForeColor = Theme.Ok };
    private readonly Label _lblHint = new() { AutoSize = true, ForeColor = Theme.TextMuted };
    private readonly Button _btnSave = new() { Text = "SIMPAN PEMBELIAN (F9)", Width = 230, Height = 44 };
    private readonly Button _btnHistory = new() { Text = "Riwayat pembelian", AutoSize = true };

    public FrmPembelian()
    {
        Text = "Pembelian Stok";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1020, 600);
        KeyPreview = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 8, 8, 0) };
        top.Controls.Add(new Label { Text = "Pemasok", AutoSize = true, Margin = new Padding(3, 6, 3, 0) });
        top.Controls.Add(_cmbSupplier);
        top.Controls.Add(new Label { Text = "Tanggal", AutoSize = true, Margin = new Padding(12, 6, 3, 0) });
        top.Controls.Add(_dtDate);
        top.Controls.Add(_txtNote);
        top.Controls.Add(_btnHistory);

        var searchPanel = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(6) };
        searchPanel.Controls.Add(_txtSearch);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 64, Padding = new Padding(10), FlowDirection = FlowDirection.RightToLeft };
        bottom.Controls.Add(_btnSave);
        bottom.Controls.Add(_lblTotal);
        bottom.Controls.Add(new Label { Text = "TOTAL", AutoSize = true, Margin = new Padding(3, 14, 3, 0) });
        bottom.Controls.Add(_lblHint);

        AddCol("Barang", "ItemName", 300, false, true);
        AddCol("Jumlah", "Quantity", 90, true, false, "N0", true);
        AddCol("Satuan", "UnitName", 90, false);
        AddCol("Harga beli / satuan", "UnitPrice", 150, true, false, "N0", true);
        AddCol("Subtotal", "LineTotal", 130, false, false, "N0", true);
        _grid.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        _grid.RowTemplate.Height = 30;
        _grid.DataSource = _lines;

        Controls.Add(_grid);
        Controls.Add(searchPanel);
        Controls.Add(top);
        Controls.Add(bottom);
        _grid.BringToFront();

        _cmbSupplier.Items.AddRange(PurchaseService.ListSuppliers().Cast<object>().ToArray());
        UpdateTotal();

        _txtSearch.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { SearchProduct(); e.Handled = true; e.SuppressKeyPress = true; } };
        _grid.CellEndEdit += (_, e) => { if (e.RowIndex >= 0 && e.RowIndex < _lines.Count) { _lines.ResetItem(e.RowIndex); UpdateTotal(); } };
        _grid.DataError += (_, e) => { e.ThrowException = false; _grid.CancelEdit(); _lblHint.Text = "Isi dengan angka."; };
        _btnSave.Click += (_, _) => SavePurchase();
        _btnHistory.Click += (_, _) => { using var f = new FrmRiwayatPembelian(); f.ShowDialog(this); };
        KeyDown += OnFormKeyDown;
        FormClosing += (_, e) =>
        {
            if (_lines.Count > 0)
            {
                if (MessageBox.Show("Pembelian belum disimpan. Tutup dan buang isinya?", "Pembelian",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { e.Cancel = true; return; }
                DraftService.Delete(DraftName);          // sengaja dibuang: jangan ditawarkan lagi
            }
        };

        // Simpan otomatis ke draft setiap ada perubahan (aman dari listrik padam).
        _lines.ListChanged += (_, _) => SaveDraft();
        _cmbSupplier.TextChanged += (_, _) => SaveDraft();
        _txtNote.TextChanged += (_, _) => SaveDraft();
        _dtDate.ValueChanged += (_, _) => SaveDraft();

        Shown += (_, _) => { OfferRestore(); _txtSearch.Focus(); };
    }

    private void AddCol(string header, string prop, int width, bool editable, bool fill = false, string? format = null, bool right = false)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = width, ReadOnly = !editable, Name = prop };
        if (format != null) c.DefaultCellStyle.Format = format;
        if (right) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        if (editable) c.DefaultCellStyle.BackColor = Theme.RowWarn;
        _grid.Columns.Add(c);
    }

    private const string DraftName = "pembelian";
    private bool _restoring;

    private void SaveDraft()
    {
        if (_restoring) return;
        if (_lines.Count == 0) { DraftService.Delete(DraftName); return; }
        DraftService.Save(DraftName, new PurchaseDraft
        {
            Supplier = _cmbSupplier.Text, Date = _dtDate.Value, Note = _txtNote.Text, SavedAt = DateTime.Now,
            Lines = _lines.Select(l => new PurchaseDraftLine
            {
                ProductId = l.ProductId, Sku = l.Product?.Sku ?? "", ItemName = l.ItemName, UnitName = l.UnitName,
                Quantity = l.Quantity, QtyInBase = l.QtyInBase, UnitPrice = l.UnitPrice
            }).ToList()
        });
    }

    /// <summary>Dipanggil saat layar dibuka: tawarkan melanjutkan pembelian yang tadi belum sempat disimpan.</summary>
    private void OfferRestore()
    {
        var d = DraftService.Load<PurchaseDraft>(DraftName);
        if (d == null || d.Lines.Count == 0 || _lines.Count > 0) return;

        var total = d.Lines.Sum(l => l.Quantity * l.UnitPrice);
        var ask = MessageBox.Show(
            $"Ditemukan pembelian yang BELUM DISIMPAN.\n\nTersimpan otomatis: {d.SavedAt:dd/MM/yyyy HH:mm}\n" +
            $"Pemasok: {(string.IsNullOrWhiteSpace(d.Supplier) ? "-" : d.Supplier)}\nIsi: {d.Lines.Count} barang, total {CurrencyHelper.Format(total)}\n\n" +
            "Lanjutkan pekerjaan tadi?\n(Ya = pulihkan,  Tidak = buang)",
            "Pulihkan pembelian", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (ask != DialogResult.Yes) { DraftService.Delete(DraftName); return; }

        int missing = 0;
        _restoring = true;
        try
        {
            _cmbSupplier.Text = d.Supplier;
            _txtNote.Text = d.Note;
            try { _dtDate.Value = d.Date; } catch { /* tanggal tidak valid: pakai hari ini */ }
            foreach (var l in d.Lines)
            {
                var p = ProductService.Search(string.IsNullOrWhiteSpace(l.Sku) ? l.ItemName : l.Sku, true).FirstOrDefault(x => x.Id == l.ProductId);
                if (p == null) { missing++; continue; }
                _lines.Add(new PurchaseLine
                {
                    ProductId = p.Id, ItemName = p.Name, UnitName = l.UnitName, Quantity = l.Quantity, QtyInBase = l.QtyInBase,
                    UnitPrice = l.UnitPrice, Product = p, Units = ProductService.GetUnits(p.Id)
                });
            }
        }
        finally { _restoring = false; }

        UpdateTotal();
        SaveDraft();
        _lblHint.Text = missing == 0
            ? "Pembelian dipulihkan. Periksa isinya, lalu simpan dengan F9."
            : $"Dipulihkan, tetapi {missing} barang tidak ditemukan lagi (periksa menu Barang). Periksa isinya, lalu F9.";
    }

    private PurchaseLine? Selected => _grid.CurrentRow?.DataBoundItem as PurchaseLine;

    private void SearchProduct()
    {
        var q = _txtSearch.Text.Trim();
        if (q.Length == 0) return;

        var results = ProductService.Search(q, false);
        Product? chosen = null;
        if (results.Count == 0) { _lblHint.Text = $"\"{q}\" tidak ditemukan. Tambahkan dulu di menu Barang."; return; }
        if (results.Count == 1) chosen = results[0];
        else
        {
            using var dlg = new FrmPilihItem("Pilih barang",
                results.Select(p => ($"{p.Name}   [{p.Sku}]   stok {p.Stock} {p.BaseUnit}   HPP {CurrencyHelper.Format(p.AvgCost)}", (object)p)));
            if (dlg.ShowDialog(this) == DialogResult.OK) chosen = dlg.SelectedTag as Product;
        }

        _txtSearch.Clear();
        if (chosen != null) AddProduct(chosen);
        _txtSearch.Focus();
    }

    private void AddProduct(Product p)
    {
        var line = new PurchaseLine
        {
            ProductId = p.Id, ItemName = p.Name, UnitName = p.BaseUnit, Quantity = 1, QtyInBase = 1,
            UnitPrice = p.AvgCost, Product = p, Units = ProductService.GetUnits(p.Id)
        };
        _lines.Add(line);
        UpdateTotal();
        _lblHint.Text = $"{p.Name}: isi jumlah dan harga beli (HPP sekarang {CurrencyHelper.Format(p.AvgCost)} / {p.BaseUnit}).";
        _grid.Focus();
        _grid.CurrentCell = _grid.Rows[^1].Cells["Quantity"];
        _grid.BeginEdit(true);
    }

    private void ChangeUnit()
    {
        var line = Selected;
        if (line?.Product == null) return;
        var p = line.Product;

        var options = new List<(string, object)> { ($"{p.BaseUnit}  (satuan terkecil)", 0L) };
        options.AddRange(line.Units.Select(u => ((string)$"{u.UnitName}  (isi {u.QtyInBase} {p.BaseUnit})", (object)u.Id)));
        using var dlg = new FrmPilihItem("Satuan pembelian", options);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.SelectedTag is not long pick) return;

        if (pick == 0) { line.UnitName = p.BaseUnit; line.QtyInBase = 1; }
        else { var u = line.Units.First(x => x.Id == pick); line.UnitName = u.UnitName; line.QtyInBase = u.QtyInBase; }
        line.UnitPrice = p.AvgCost * line.QtyInBase;      // saran harga; ubah sesuai nota pemasok
        _lines.ResetItem(_lines.IndexOf(line));
        UpdateTotal();
        _lblHint.Text = "Satuan diganti. Periksa harga beli per satuan ini.";
    }

    private void UpdateTotal() => _lblTotal.Text = CurrencyHelper.Format(_lines.Sum(l => l.LineTotal));

    private void SavePurchase()
    {
        if (_grid.IsCurrentCellInEditMode) _grid.EndEdit();
        if (_lines.Count == 0) { _lblHint.Text = "Belum ada barang."; return; }

        var summary = string.Join("\n", _lines.Take(8).Select(l => $"- {l.ItemName}: {l.Quantity:N0} {l.UnitName} x {CurrencyHelper.Format(l.UnitPrice)}"));
        if (_lines.Count > 8) summary += $"\n... dan {_lines.Count - 8} lainnya";
        if (MessageBox.Show($"Simpan pembelian?\n\n{summary}\n\nTotal {CurrencyHelper.Format(_lines.Sum(l => l.LineTotal))}\n\n" +
                            "Stok dan HPP rata-rata akan diperbarui.", "Konfirmasi", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            var no = PurchaseService.Save(_lines.ToList(), _cmbSupplier.Text, _dtDate.Value, _txtNote.Text, AuthService.CurrentUser!.Id);
            _lines.Clear();
            UpdateTotal();
            _txtNote.Clear();
            _lblHint.Text = $"Tersimpan: {no}";
        }
        catch (Exception ex)
        {
            MessageBox.Show("Pembelian GAGAL disimpan. Tidak ada data yang berubah.\n\n" + ex.Message,
                "Pembelian", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        _txtSearch.Focus();
    }

    private void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.F2: _txtSearch.Focus(); _txtSearch.SelectAll(); break;
            case Keys.F5: ChangeUnit(); break;
            case Keys.F7:
                if (Selected != null) { _grid.Focus(); _grid.CurrentCell = _grid.CurrentRow!.Cells["Quantity"]; _grid.BeginEdit(true); }
                break;
            case Keys.F9: SavePurchase(); break;
            case Keys.Delete:
                if (_grid.Focused && !_grid.IsCurrentCellInEditMode && Selected != null) { _lines.Remove(Selected); UpdateTotal(); }
                else return;
                break;
            case Keys.Escape:
                if (_grid.IsCurrentCellInEditMode) _grid.CancelEdit(); else Close();
                break;
            default: return;
        }
        e.Handled = true;
        e.SuppressKeyPress = true;
    }
}
