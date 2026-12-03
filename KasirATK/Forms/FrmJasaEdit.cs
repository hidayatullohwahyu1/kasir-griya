using KasirATK.UI;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Tambah / ubah satu varian jasa beserta tarif bertingkat dan aturan harganya.</summary>
public class FrmJasaEdit : ThemedForm
{
    private sealed record ModeItem(string Code, string Text)
    {
        public override string ToString() => Text;
    }

    private static readonly ModeItem[] Modes =
    {
        new(InputModes.Qty, "Jumlah langsung"),
        new(InputModes.Pages, "Halaman × rangkap (fotokopi / print)"),
        new(InputModes.Thickness, "Tebal dokumen + jumlah buku (jilid)"),
    };

    private readonly ServiceVariant? _existing;
    private readonly ComboBox _cmbService = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly TextBox _txtName = new();
    private readonly ComboBox _cmbUnit = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly TextBox _txtSort = new() { Text = "0" };
    private readonly ComboBox _cmbMaterial = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtMaterialQty = new() { Text = "0" };
    private readonly TextBox _txtCost = new() { Text = "0" };
    private readonly ComboBox _cmbMode = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtGroup = new();
    private readonly TextBox _txtPackQty = new() { Text = "0" };
    private readonly TextBox _txtPackPrice = new() { Text = "0" };
    private readonly ComboBox _cmbOdd = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtMaxSize = new() { Text = "0" };
    private readonly TextBox _txtBon = new() { Text = "0" };
    private readonly CheckBox _chkQuick = new() { Text = "Tombol cepat di kasir", AutoSize = true };
    private readonly CheckBox _chkActive = new() { Text = "Aktif", Checked = true, AutoSize = true };
    private readonly GroupBox _grpTiers = new() { Dock = DockStyle.Fill, Padding = new Padding(8) };
    private readonly DataGridView _gridTiers = new()
    {
        Dock = DockStyle.Fill, AllowUserToDeleteRows = true, RowHeadersVisible = false,
        BackgroundColor = Theme.Card, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };
    private readonly Label _lblHelp = new() { Dock = DockStyle.Top, Height = 72, ForeColor = Theme.TextMuted, Padding = new Padding(12, 4, 12, 0) };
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
        ClientSize = new Size(880, 640);
        AcceptButton = _btnSave;
        CancelButton = _btnCancel;

        var form = new TableLayoutPanel { Dock = DockStyle.Top, Height = 330, ColumnCount = 4, Padding = new Padding(12, 12, 12, 0) };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        AddRow(form, "Jasa (mis. Fotokopi)", _cmbService, "Varian (mis. 1 sisi)", _txtName);
        AddRow(form, "Satuan", _cmbUnit, "Urutan tombol", _txtSort);
        AddRow(form, "Bahan yang terpakai", _cmbMaterial, "Pakai bahan per unit", _txtMaterialQty);
        AddRow(form, "Estimasi biaya per unit", _txtCost, "Harga bon (0 = harga biasa)", _txtBon);
        AddRow(form, "Cara isi jumlah", _cmbMode, "Kelompok harga partai", _txtGroup);
        AddRow(form, "Paket: isi (0 = tanpa)", _txtPackQty, "Paket: harga per paket", _txtPackPrice);
        AddRow(form, "Halaman ganjil dihitung", _cmbOdd, "Tebal maksimal (lembar)", _txtMaxSize);
        AddRow(form, "", _chkQuick, "", _chkActive);
        foreach (Control c in form.Controls) if (c is TextBox or ComboBox) c.Dock = DockStyle.Fill;

        _gridTiers.Columns.Add("min", "Mulai dari jumlah");
        _gridTiers.Columns.Add("price", "Harga per satuan (Rp)");
        _grpTiers.Controls.Add(_gridTiers);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        bottom.Controls.Add(_btnCancel);
        bottom.Controls.Add(_btnSave);
        bottom.Controls.Add(_lblError);

        Controls.Add(_grpTiers);
        Controls.Add(_lblHelp);
        Controls.Add(bottom);
        Controls.Add(form);
        form.BringToFront();
        _lblHelp.BringToFront();
        _grpTiers.BringToFront();
        bottom.SendToBack();

        _cmbService.Items.AddRange(ServiceCatalog.ListServiceNames().Cast<object>().ToArray());
        _cmbUnit.Items.AddRange(new object[] { "lembar", "buku", "jilid", "pekerjaan", "halaman", "meter", "pcs" });
        _cmbMode.Items.AddRange(Modes.Cast<object>().ToArray());

        var materials = new List<Product> { new() { Id = 0, Name = "(tanpa bahan)" } };
        materials.AddRange(ProductService.Search(null, false));
        _cmbMaterial.DataSource = materials;
        _cmbMaterial.DisplayMember = nameof(Product.Name);
        _cmbMaterial.ValueMember = nameof(Product.Id);

        var odds = new List<ServiceVariant> { new() { Id = 0, Name = "(tidak ada / 1 sisi)" } };
        odds.AddRange(ServiceCatalog.ListVariants(true).Where(v => v.Id != existing?.Id && v.InputMode == InputModes.Pages));
        _cmbOdd.DataSource = odds;
        _cmbOdd.DisplayMember = nameof(ServiceVariant.FullName);
        _cmbOdd.ValueMember = nameof(ServiceVariant.Id);

        if (existing == null)
        {
            _cmbUnit.Text = "lembar";
            _cmbMode.SelectedIndex = 0;
            _gridTiers.Rows.Add(1, "");
        }
        else
        {
            _cmbService.Text = existing.ServiceName;
            _txtName.Text = existing.Name;
            _cmbUnit.Text = existing.Unit;
            _txtSort.Text = existing.SortOrder.ToString();
            _cmbMaterial.SelectedValue = existing.MaterialProductId ?? 0L;
            _txtMaterialQty.Text = existing.MaterialQty.ToString();
            _txtCost.Text = existing.UnitCost.ToString();
            _cmbMode.SelectedIndex = Math.Max(0, Array.FindIndex(Modes, m => m.Code == existing.InputMode));
            _txtGroup.Text = existing.PriceGroup ?? "";
            _txtPackQty.Text = existing.PackQty.ToString();
            _txtPackPrice.Text = existing.PackPrice.ToString();
            _cmbOdd.SelectedValue = existing.OddVariantId ?? 0L;
            _txtMaxSize.Text = existing.MaxSize.ToString();
            _txtBon.Text = existing.BonPrice.ToString();
            _chkQuick.Checked = existing.IsQuick;
            _chkActive.Checked = existing.IsActive;
            foreach (var t in ServiceCatalog.GetTiers(existing.Id))
                _gridTiers.Rows.Add(t.MinQty, t.Price);
        }

        _cmbMode.SelectedIndexChanged += (_, _) => UpdateModeUi();
        UpdateModeUi();
        _btnSave.Click += (_, _) => Save();
        Shown += (_, _) => _cmbService.Focus();
    }

    private string Mode => (_cmbMode.SelectedItem as ModeItem)?.Code ?? InputModes.Qty;

    private void UpdateModeUi()
    {
        bool thick = Mode == InputModes.Thickness, pages = Mode == InputModes.Pages;
        _cmbOdd.Enabled = pages;
        _txtMaxSize.Enabled = thick;
        _txtPackQty.Enabled = _txtPackPrice.Enabled = !thick;
        _txtGroup.Enabled = !thick;
        _gridTiers.Columns[0].HeaderText = thick ? "Mulai tebal (lembar)" : "Mulai dari jumlah";
        _gridTiers.Columns[1].HeaderText = thick ? "Harga per buku (Rp)" : "Harga per satuan (Rp)";
        _grpTiers.Text = thick
            ? "Tarif menurut tebal dokumen: mulai tebal berapa lembar, harga per buku (wajib ada yang mulai dari 1)"
            : "Tarif bertingkat: mulai dari jumlah berapa, harga per satuan (wajib ada yang mulai dari 1)";
        _lblHelp.Text = thick
            ? "Kasir mengisi tebal dokumen dan jumlah buku. Lebih tebal dari \"tebal maksimal\" ditolak (pakai Lainnya)."
            : "Kelompok harga partai: semua varian dengan kelompok sama (mis. FOTOKOPI) dijumlah per nota untuk memilih tingkat tarif. " +
              "Paket: tiap N satuan = harga paket, hanya selama belum harga partai. Halaman ganjil: untuk varian 2 sisi, " +
              "lembar terakhir yang tercetak 1 sisi dihitung sebagai varian yang dipilih.";
    }

    private static void AddRow(TableLayoutPanel t, string label1, Control c1, string label2, Control c2)
    {
        t.Controls.Add(new Label { Text = label1, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 0, 6) });
        t.Controls.Add(c1);
        t.Controls.Add(new Label { Text = label2, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 6, 0, 6) });
        t.Controls.Add(c2);
    }

    private void Save()
    {
        _lblError.Text = "";

        if (string.IsNullOrWhiteSpace(_cmbService.Text)) { Fail("Nama jasa wajib diisi."); return; }
        if (string.IsNullOrWhiteSpace(_txtName.Text)) { Fail("Nama varian wajib diisi."); return; }
        if (string.IsNullOrWhiteSpace(_cmbUnit.Text)) { Fail("Satuan wajib diisi."); return; }
        if (!CurrencyHelper.TryParse(_txtMaterialQty.Text, out var matQty)) { Fail("Pakai bahan harus angka (isi 0 bila tanpa bahan)."); return; }
        if (!CurrencyHelper.TryParse(_txtCost.Text, out var cost)) { Fail("Estimasi biaya harus angka."); return; }
        if (!CurrencyHelper.TryParse(_txtSort.Text, out var sort)) sort = 0;
        if (!CurrencyHelper.TryParse(_txtPackQty.Text, out var packQty)) packQty = 0;
        if (!CurrencyHelper.TryParse(_txtPackPrice.Text, out var packPrice)) packPrice = 0;
        if (!CurrencyHelper.TryParse(_txtMaxSize.Text, out var maxSize)) maxSize = 0;
        if (!CurrencyHelper.TryParse(_txtBon.Text, out var bon)) { Fail("Harga bon harus angka (isi 0 bila sama dengan harga biasa)."); return; }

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
        v.SortOrder = sort;
        v.InputMode = Mode;
        bool thick = v.InputMode == InputModes.Thickness;
        v.PriceGroup = thick ? null : _txtGroup.Text;
        v.PackQty = thick ? 0 : packQty;
        v.PackPrice = thick ? 0 : packPrice;
        v.OddVariantId = v.InputMode == InputModes.Pages && _cmbOdd.SelectedValue is long odd && odd > 0 ? odd : null;
        v.MaxSize = thick ? maxSize : 0;
        v.BonPrice = bon;

        err = ServiceCatalog.ValidateRules(v);
        if (err != null) { Fail(err); return; }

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
