using KasirATK.UI;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Tambah / ubah satu varian jasa beserta tarif bertingkat.</summary>
public class FrmJasaEdit : ThemedForm
{
    private readonly ServiceVariant? _existing;
    private readonly ComboBox _cmbService = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly TextBox _txtName = new();
    private readonly ComboBox _cmbUnit = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly ComboBox _cmbMaterial = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtMaterialQty = new() { Text = "0" };
    private readonly TextBox _txtCost = new() { Text = "0" };
    private readonly CheckBox _chkQuick = new() { Text = "Tampil sebagai tombol cepat di kasir", AutoSize = true };
    private readonly CheckBox _chkActive = new() { Text = "Aktif", Checked = true, AutoSize = true };
    private readonly DataGridView _gridTiers = new()
    {
        Dock = DockStyle.Fill, AllowUserToDeleteRows = true, RowHeadersVisible = false,
        BackgroundColor = Theme.Card, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };
    private readonly Label _lblError = new() { ForeColor = Theme.Error, AutoSize = true };
    private readonly Button _btnSave = new() { Text = "Simpan", Height = 34, Width = 100 };
    private readonly Button _btnCancel = new() { Text = "Batal", Height = 34, Width = 80 };

    public FrmJasaEdit(ServiceVariant? existing)
    {
        _existing = existing;
        Text = existing == null ? "Tambah Varian Jasa" : "Ubah Varian Jasa";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(520, 640);
        AcceptButton = _btnSave;
        CancelButton = _btnCancel;

        var form = new TableLayoutPanel { Dock = DockStyle.Top, Height = 300, ColumnCount = 2, Padding = new Padding(12) };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(form, "Jasa (mis. Fotokopi)", _cmbService);
        AddRow(form, "Varian (mis. A4 Hitam Putih)", _txtName);
        AddRow(form, "Satuan", _cmbUnit);
        AddRow(form, "Bahan yang terpakai", _cmbMaterial);
        AddRow(form, "Pakai bahan per unit", _txtMaterialQty);
        AddRow(form, "Estimasi biaya per unit", _txtCost);
        AddRow(form, "", _chkQuick);
        AddRow(form, "", _chkActive);
        foreach (Control c in form.Controls) if (c is TextBox or ComboBox) c.Dock = DockStyle.Fill;

        var grp = new GroupBox
        {
            Text = "Tarif bertingkat: mulai dari jumlah berapa, harga per satuan (wajib ada yang mulai dari 1)",
            Dock = DockStyle.Fill, Padding = new Padding(8)
        };
        _gridTiers.Columns.Add("min", "Mulai dari jumlah");
        _gridTiers.Columns.Add("price", "Harga per satuan (Rp)");
        grp.Controls.Add(_gridTiers);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 70, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        bottom.Controls.Add(_btnCancel);
        bottom.Controls.Add(_btnSave);
        bottom.Controls.Add(_lblError);

        Controls.Add(grp);
        Controls.Add(bottom);
        Controls.Add(form);
        form.BringToFront();
        grp.BringToFront();
        bottom.SendToBack();

        _cmbService.Items.AddRange(ServiceCatalog.ListServiceNames().Cast<object>().ToArray());
        _cmbUnit.Items.AddRange(new object[] { "lembar", "jilid", "pekerjaan", "halaman", "meter", "pcs" });

        var materials = new List<Product> { new() { Id = 0, Name = "(tanpa bahan)" } };
        materials.AddRange(ProductService.Search(null, false));
        _cmbMaterial.DataSource = materials;
        _cmbMaterial.DisplayMember = nameof(Product.Name);
        _cmbMaterial.ValueMember = nameof(Product.Id);

        if (existing == null)
        {
            _cmbUnit.Text = "lembar";
            _gridTiers.Rows.Add(1, "");
        }
        else
        {
            _cmbService.Text = existing.ServiceName;
            _txtName.Text = existing.Name;
            _cmbUnit.Text = existing.Unit;
            _cmbMaterial.SelectedValue = existing.MaterialProductId ?? 0L;
            _txtMaterialQty.Text = existing.MaterialQty.ToString();
            _txtCost.Text = existing.UnitCost.ToString();
            _chkQuick.Checked = existing.IsQuick;
            _chkActive.Checked = existing.IsActive;
            foreach (var t in ServiceCatalog.GetTiers(existing.Id))
                _gridTiers.Rows.Add(t.MinQty, t.Price);
        }

        _btnSave.Click += (_, _) => Save();
        Shown += (_, _) => _cmbService.Focus();
    }

    private static void AddRow(TableLayoutPanel t, string label, Control c)
    {
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 0, 6) });
        t.Controls.Add(c);
    }

    private void Save()
    {
        _lblError.Text = "";

        if (string.IsNullOrWhiteSpace(_cmbService.Text)) { Fail("Nama jasa wajib diisi."); return; }
        if (string.IsNullOrWhiteSpace(_txtName.Text)) { Fail("Nama varian wajib diisi."); return; }
        if (string.IsNullOrWhiteSpace(_cmbUnit.Text)) { Fail("Satuan wajib diisi."); return; }
        if (!CurrencyHelper.TryParse(_txtMaterialQty.Text, out var matQty)) { Fail("Pakai bahan harus angka (isi 0 bila tanpa bahan)."); return; }
        if (!CurrencyHelper.TryParse(_txtCost.Text, out var cost)) { Fail("Estimasi biaya harus angka."); return; }

        long? materialId = _cmbMaterial.SelectedValue is long id && id > 0 ? id : null;
        if (materialId == null) matQty = 0;
        if (materialId != null && matQty <= 0) { Fail("Isi pemakaian bahan (mis. 1 lembar kertas per unit)."); return; }

        var tiers = new List<PriceTier>();
        foreach (DataGridViewRow r in _gridTiers.Rows)
        {
            if (r.IsNewRow) continue;
            var minText = r.Cells[0].Value?.ToString();
            var priceText = r.Cells[1].Value?.ToString();
            if (string.IsNullOrWhiteSpace(minText) && string.IsNullOrWhiteSpace(priceText)) continue;
            if (!CurrencyHelper.TryParse(minText, out var min)) { Fail("Jumlah mulai pada tarif harus angka."); return; }
            if (!CurrencyHelper.TryParse(priceText, out var price)) { Fail("Harga pada tarif harus angka."); return; }
            tiers.Add(new PriceTier { MinQty = min, Price = price });
        }
        var err = PricingService.Validate(tiers);
        if (err != null) { Fail(err); return; }

        var v = _existing != null ? new ServiceVariant { Id = _existing.Id } : new ServiceVariant();
        v.Name = _txtName.Text.Trim();
        v.Unit = _cmbUnit.Text.Trim();
        v.MaterialProductId = materialId;
        v.MaterialQty = matQty;
        v.UnitCost = cost;
        v.IsQuick = _chkQuick.Checked;
        v.IsActive = _chkActive.Checked;

        try
        {
            ServiceCatalog.SaveVariant(v, _cmbService.Text, tiers);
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
