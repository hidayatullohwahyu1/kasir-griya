using KasirATK.UI;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Tambah / ubah satu pelanggan.</summary>
public class FrmPelangganEdit : ThemedForm
{
    private readonly TextBox _txtName = new() { Width = 320 };
    private readonly TextBox _txtPhone = new() { Width = 320 };
    private readonly TextBox _txtAddress = new() { Width = 320, Height = 60, Multiline = true };
    private readonly Label _lblError = new() { ForeColor = Theme.Error, AutoSize = true };
    private readonly Customer _customer;

    public FrmPelangganEdit(Customer? existing)
    {
        _customer = existing == null ? new Customer() : new Customer
        {
            Id = existing.Id, Name = existing.Name, Phone = existing.Phone, Address = existing.Address, IsActive = existing.IsActive
        };
        Text = existing == null ? "Pelanggan baru" : "Ubah pelanggan";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(380, 300);

        var save = new Button { Text = "Simpan", Height = 40, Dock = DockStyle.Bottom };
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(16) };
        panel.Controls.Add(new Label { Text = "Nama *", AutoSize = true });
        panel.Controls.Add(_txtName);
        panel.Controls.Add(new Label { Text = "No. HP", AutoSize = true, Margin = new Padding(3, 8, 3, 0) });
        panel.Controls.Add(_txtPhone);
        panel.Controls.Add(new Label { Text = "Alamat", AutoSize = true, Margin = new Padding(3, 8, 3, 0) });
        panel.Controls.Add(_txtAddress);
        panel.Controls.Add(_lblError);
        Controls.Add(panel);
        Controls.Add(save);
        panel.BringToFront();
        AcceptButton = save;

        _txtName.Text = _customer.Name;
        _txtPhone.Text = _customer.Phone ?? "";
        _txtAddress.Text = _customer.Address ?? "";

        save.Click += (_, _) =>
        {
            try
            {
                _customer.Name = _txtName.Text.Trim();
                _customer.Phone = string.IsNullOrWhiteSpace(_txtPhone.Text) ? null : _txtPhone.Text.Trim();
                _customer.Address = string.IsNullOrWhiteSpace(_txtAddress.Text) ? null : _txtAddress.Text.Trim();
                CustomerService.Save(_customer);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex) { _lblError.Text = ex.Message; }
        };
        Shown += (_, _) => _txtName.Focus();
    }
}
