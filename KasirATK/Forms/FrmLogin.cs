using KasirATK.UI;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>
/// Login PIN. Jika belum ada pengguna sama sekali, form berubah menjadi
/// pembuatan akun pemilik pertama.
/// </summary>
public class FrmLogin : ThemedForm
{
    private readonly bool _setupMode;
    private readonly ComboBox _cmbUser = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtName = new();
    private readonly TextBox _txtPin = new() { UseSystemPasswordChar = true, MaxLength = 8 };
    private readonly TextBox _txtPin2 = new() { UseSystemPasswordChar = true, MaxLength = 8 };
    private readonly Button _btnOk = new() { Text = "Masuk", Height = 36 };
    private readonly Label _lblError = new() { ForeColor = Theme.Error, AutoSize = true };

    public FrmLogin()
    {
        _setupMode = !AuthService.HasAnyUser();

        Text = _setupMode ? "Kasir Griya - Buat Akun Pemilik" : "Kasir Griya - Masuk";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(340, _setupMode ? 250 : 190);
        AcceptButton = _btnOk;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            AutoSize = false
        };
        Controls.Add(layout);

        if (_setupMode)
        {
            layout.Controls.Add(new Label { Text = "Pertama kali dipakai. Buat akun pemilik.", AutoSize = true });
            layout.Controls.Add(new Label { Text = "Nama", AutoSize = true });
            layout.Controls.Add(_txtName);
            layout.Controls.Add(new Label { Text = "PIN (4-8 angka)", AutoSize = true });
            layout.Controls.Add(_txtPin);
            layout.Controls.Add(new Label { Text = "Ulangi PIN", AutoSize = true });
            layout.Controls.Add(_txtPin2);
            _btnOk.Text = "Buat Akun & Masuk";
        }
        else
        {
            layout.Controls.Add(new Label { Text = "Pengguna", AutoSize = true });
            layout.Controls.Add(_cmbUser);
            layout.Controls.Add(new Label { Text = "PIN", AutoSize = true });
            layout.Controls.Add(_txtPin);

            var users = AuthService.GetActiveUsers();
            _cmbUser.DisplayMember = nameof(User.Name);
            _cmbUser.ValueMember = nameof(User.Id);
            _cmbUser.DataSource = users;
        }

        foreach (Control c in layout.Controls)
            if (c is TextBox or ComboBox) c.Dock = DockStyle.Top;

        layout.Controls.Add(_lblError);
        _btnOk.Dock = DockStyle.Top;
        layout.Controls.Add(_btnOk);

        _btnOk.Click += (_, _) => Submit();
        Shown += (_, _) => { (_setupMode ? _txtName : (Control)_txtPin).Focus(); Helpers.Perf.Mark("login tampil"); };
    }

    private void Submit()
    {
        _lblError.Text = "";
        var pin = _txtPin.Text.Trim();

        if (pin.Length < 4 || !pin.All(char.IsDigit))
        {
            _lblError.Text = "PIN harus 4-8 angka.";
            return;
        }

        if (_setupMode)
        {
            if (string.IsNullOrWhiteSpace(_txtName.Text))
            {
                _lblError.Text = "Nama wajib diisi.";
                return;
            }
            if (pin != _txtPin2.Text.Trim())
            {
                _lblError.Text = "PIN tidak sama.";
                return;
            }

            AuthService.CreateFirstOwner(_txtName.Text, pin);
            var created = AuthService.GetActiveUsers().First();
            AuthService.Login(created.Id, pin);
        }
        else
        {
            if (_cmbUser.SelectedValue is not long id || !AuthService.Login(id, pin))
            {
                _lblError.Text = "PIN salah.";
                _txtPin.Clear();
                _txtPin.Focus();
                return;
            }
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
