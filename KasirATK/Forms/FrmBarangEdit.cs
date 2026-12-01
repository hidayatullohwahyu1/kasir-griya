using KasirATK.UI;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Tambah / ubah satu barang beserta satuan ganda (rim, lusin, dus, ...).</summary>
public class FrmBarangEdit : ThemedForm
{
    private readonly Product? _existing;
    private readonly TextBox _txtSku = new();
    private readonly TextBox _txtBarcode = new();
    private readonly TextBox _txtName = new();
    private readonly ComboBox _cmbCategory = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cmbUnit = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly TextBox _txtSell = new();
    private readonly TextBox _txtCost = new();
    private readonly TextBox _txtMin = new() { Text = "0" };
    private readonly TextBox _txtInitStock = new() { Text = "0" };
    private readonly CheckBox _chkActive = new() { Text = "Aktif", Checked = true, AutoSize = true };
    private readonly DataGridView _gridUnits = new()
    {
        Dock = DockStyle.Fill, AllowUserToDeleteRows = true, RowHeadersVisible = false,
        BackgroundColor = Theme.Card, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };
    private readonly Label _lblError = new() { ForeColor = Theme.Error, AutoSize = true };
    private readonly Button _btnSave = new() { Text = "Simpan", Height = 34, Width = 100 };
    private readonly Button _btnCancel = new() { Text = "Batal", Height = 34, Width = 80 };

    public FrmBarangEdit(Product? existing)
    {
        _existing = existing;
        Text = existing == null ? "Tambah Barang" : "Ubah Barang";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(520, 640);
        AcceptButton = _btnSave;
        CancelButton = _btnCancel;

        var form = new TableLayoutPanel { Dock = DockStyle.Top, Height = 360, ColumnCount = 2, Padding = new Padding(12) };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        AddRow(form, "Kode barang (SKU)", _txtSku);
        AddRow(form, "Barcode (opsional)", _txtBarcode);
        AddRow(form, "Nama barang", _txtName);
        AddRow(form, "Kategori", _cmbCategory);
        AddRow(form, "Satuan terkecil", _cmbUnit);
        AddRow(form, "Harga jual / satuan terkecil", _txtSell);
        AddRow(form, "HPP (harga beli) / satuan", _txtCost);
        AddRow(form, "Stok minimum", _txtMin);
        AddRow(form, existing == null ? "Stok awal (satuan terkecil)" : "Stok saat ini", _txtInitStock);
        AddRow(form, "", _chkActive);

        _cmbUnit.Items.AddRange(new object[] { "pcs", "lembar", "pak", "botol", "buah", "meter", "roll" });
        foreach (Control c in form.Controls) if (c is TextBox or ComboBox) c.Dock = DockStyle.Fill;

        var grpUnits = new GroupBox { Text = "Satuan lain (mis. 1 rim = 500 lembar). Kosongkan bila tidak ada.", Dock = DockStyle.Fill, Padding = new Padding(8) };
        _gridUnits.Columns.Add("unit", "Nama satuan");
        _gridUnits.Columns.Add("qty", "Isi (satuan terkecil)");
        _gridUnits.Columns.Add("price", "Harga jual / satuan ini");
        grpUnits.Controls.Add(_gridUnits);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 70, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        bottom.Controls.Add(_btnCancel);
        bottom.Controls.Add(_btnSave);
        bottom.Controls.Add(_lblError);

        Controls.Add(grpUnits);
        Controls.Add(bottom);
        Controls.Add(form);
        form.BringToFront();
        grpUnits.BringToFront();
        bottom.SendToBack();

        var cats = ProductService.GetCategories();
        _cmbCategory.DataSource = cats;
        _cmbCategory.DisplayMember = nameof(Category.Name);
        _cmbCategory.ValueMember = nameof(Category.Id);

        if (existing == null)
        {
            _txtSku.Text = ProductService.NextSku();
            _cmbUnit.Text = "pcs";
        }
        else
        {
            _txtSku.Text = existing.Sku;
            _txtBarcode.Text = existing.Barcode ?? "";
            _txtName.Text = existing.Name;
            if (existing.CategoryId.HasValue) _cmbCategory.SelectedValue = existing.CategoryId.Value;
            _cmbUnit.Text = existing.BaseUnit;
            _txtSell.Text = existing.SellPrice.ToString();
            _txtCost.Text = existing.AvgCost.ToString();
            _txtMin.Text = existing.MinStock.ToString();
            _txtInitStock.Text = existing.Stock.ToString();
            _txtInitStock.ReadOnly = true;   // stok berubah lewat pembelian/penyesuaian, bukan di sini
            _chkActive.Checked = existing.IsActive;
            foreach (var u in ProductService.GetUnits(existing.Id))
                _gridUnits.Rows.Add(u.UnitName, u.QtyInBase, u.SellPrice);
        }

        _btnSave.Click += (_, _) => Save();
        Shown += (_, _) => _txtName.Focus();
    }

    private static void AddRow(TableLayoutPanel t, string label, Control c)
    {
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 0, 6) });
        t.Controls.Add(c);
    }

    private void Save()
    {
        _lblError.Text = "";

        if (string.IsNullOrWhiteSpace(_txtSku.Text)) { Fail("Kode barang wajib diisi."); return; }
        if (string.IsNullOrWhiteSpace(_txtName.Text)) { Fail("Nama barang wajib diisi."); return; }
        var baseUnit = _cmbUnit.Text.Trim();
        if (baseUnit.Length == 0) { Fail("Satuan terkecil wajib diisi."); return; }

        if (!CurrencyHelper.TryParse(_txtSell.Text, out var sell)) { Fail("Harga jual harus berupa angka."); return; }
        if (!CurrencyHelper.TryParse(_txtCost.Text, out var cost)) { Fail("HPP/harga beli harus berupa angka (isi 0 bila belum tahu)."); return; }
        if (!CurrencyHelper.TryParse(_txtMin.Text, out var min)) { Fail("Stok minimum harus berupa angka."); return; }
        long initStock = 0;
        if (_existing == null && !CurrencyHelper.TryParse(_txtInitStock.Text, out initStock)) { Fail("Stok awal harus berupa angka."); return; }

        var units = new List<ProductUnit>();
        foreach (DataGridViewRow r in _gridUnits.Rows)
        {
            if (r.IsNewRow) continue;
            var name = (r.Cells[0].Value?.ToString() ?? "").Trim();
            var qtyText = r.Cells[1].Value?.ToString();
            var priceText = r.Cells[2].Value?.ToString();
            if (name.Length == 0 && string.IsNullOrWhiteSpace(qtyText) && string.IsNullOrWhiteSpace(priceText)) continue;

            if (name.Length == 0) { Fail("Ada baris satuan tanpa nama."); return; }
            if (string.Equals(name, baseUnit, StringComparison.OrdinalIgnoreCase)) { Fail($"Satuan \"{name}\" sama dengan satuan terkecil."); return; }
            if (!CurrencyHelper.TryParse(qtyText, out var qty) || qty < 2) { Fail($"Isi satuan \"{name}\" harus angka minimal 2."); return; }
            if (!CurrencyHelper.TryParse(priceText, out var price)) { Fail($"Harga satuan \"{name}\" harus berupa angka."); return; }
            if (units.Any(u => string.Equals(u.UnitName, name, StringComparison.OrdinalIgnoreCase))) { Fail($"Satuan \"{name}\" tertulis dua kali."); return; }
            units.Add(new ProductUnit { UnitName = name, QtyInBase = qty, SellPrice = price });
        }

        var p = _existing != null
            ? new Product { Id = _existing.Id, Stock = _existing.Stock }
            : new Product();
        p.Sku = _txtSku.Text.Trim();
        p.Barcode = string.IsNullOrWhiteSpace(_txtBarcode.Text) ? null : _txtBarcode.Text.Trim();
        p.Name = _txtName.Text.Trim();
        p.CategoryId = _cmbCategory.SelectedValue as long?;
        p.BaseUnit = baseUnit;
        p.SellPrice = sell;
        p.AvgCost = cost;
        p.MinStock = min;
        p.IsActive = _chkActive.Checked;

        try
        {
            ProductService.Save(p, units, initStock, AuthService.CurrentUser!.Id);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
        }
    }

    private void Fail(string message) => _lblError.Text = message;
}
