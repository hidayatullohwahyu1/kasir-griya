using KasirATK.UI;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Terima pesanan baru (jilid, undangan, spanduk, ...) dengan DP opsional.</summary>
public class FrmPesananBaru : ThemedForm
{
    private readonly ComboBox _cmbCustomer = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 360, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems };
    private readonly TextBox _txtPhone = new() { Width = 360 };
    private readonly TextBox _txtDesc = new() { Width = 360, Height = 70, Multiline = true };
    private readonly TextBox _txtEstimate = new() { Width = 360, TextAlign = HorizontalAlignment.Right };
    private readonly CheckBox _chkDue = new() { Text = "Tanggal janji selesai", AutoSize = true };
    private readonly DateTimePicker _dtDue = new() { Format = DateTimePickerFormat.Short, Width = 160, Enabled = false };
    private readonly TextBox _txtDp = new() { Width = 360, TextAlign = HorizontalAlignment.Right };
    private readonly ComboBox _cmbMethod = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    private readonly Label _lblError = new() { ForeColor = Theme.Error, AutoSize = true, MaximumSize = new Size(360, 0) };
    private readonly Dictionary<string, Customer> _byName = new(StringComparer.OrdinalIgnoreCase);

    public string? CreatedOrderNo { get; private set; }

    public FrmPesananBaru()
    {
        Text = "Pesanan baru";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(410, 610);

        foreach (var c in CustomerService.ListActive())
        {
            _byName[c.Name] = c;
            _cmbCustomer.Items.Add(c.Name);
        }
        _cmbMethod.Items.AddRange(new object[] { "Tunai", "Transfer", "QRIS" });
        _cmbMethod.SelectedIndex = 0;
        _dtDue.Value = DateTime.Today.AddDays(1);

        var save = new Button { Text = "Simpan pesanan", Height = 42, Dock = DockStyle.Bottom };
        var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(16), AutoScroll = true };
        void L(string t, int top = 8) => p.Controls.Add(new Label { Text = t, AutoSize = true, Margin = new Padding(3, top, 3, 0) });
        L("Nama pelanggan * (pilih atau ketik nama baru)", 0); p.Controls.Add(_cmbCustomer);
        L("No. HP"); p.Controls.Add(_txtPhone);
        L("Keterangan pesanan * (mis. Jilid skripsi 3 buku, undangan 100 lembar)"); p.Controls.Add(_txtDesc);
        L("Estimasi biaya (Rp, boleh 0 bila belum pasti)"); p.Controls.Add(_txtEstimate);
        p.Controls.Add(_chkDue); p.Controls.Add(_dtDue);
        L("DP / uang muka (Rp, boleh kosong)"); p.Controls.Add(_txtDp);
        L("Metode DP"); p.Controls.Add(_cmbMethod);
        p.Controls.Add(_lblError);
        Controls.Add(p);
        Controls.Add(save);
        p.BringToFront();

        _chkDue.CheckedChanged += (_, _) => _dtDue.Enabled = _chkDue.Checked;
        _cmbCustomer.SelectedIndexChanged += (_, _) => FillPhone();
        _cmbCustomer.Leave += (_, _) => FillPhone();
        save.Click += (_, _) => Save();
        Shown += (_, _) => _cmbCustomer.Focus();
    }

    private void FillPhone()
    {
        if (_byName.TryGetValue(_cmbCustomer.Text.Trim(), out var c) && string.IsNullOrWhiteSpace(_txtPhone.Text))
            _txtPhone.Text = c.Phone ?? "";
    }

    private void Save()
    {
        _lblError.Text = "";
        long estimate = 0, dp = 0;
        if (!string.IsNullOrWhiteSpace(_txtEstimate.Text) && !CurrencyHelper.TryParse(_txtEstimate.Text, out estimate))
        { _lblError.Text = "Estimasi biaya harus angka."; return; }
        if (!string.IsNullOrWhiteSpace(_txtDp.Text) && !CurrencyHelper.TryParse(_txtDp.Text, out dp))
        { _lblError.Text = "DP harus angka."; return; }

        var method = _cmbMethod.SelectedIndex switch { 1 => "TRANSFER", 2 => "QRIS", _ => "TUNAI" };
        try
        {
            CreatedOrderNo = OrderService.Create(
                _cmbCustomer.Text.Trim(), string.IsNullOrWhiteSpace(_txtPhone.Text) ? null : _txtPhone.Text.Trim(),
                _txtDesc.Text.Trim(), estimate, _chkDue.Checked ? _dtDue.Value.Date : null,
                dp, method, AuthService.CurrentUser!.Id);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { _lblError.Text = ex.Message; }
    }
}
