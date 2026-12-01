using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Kelola pengguna: tambah Kasir/Pemilik, reset PIN, aktif/nonaktif. Hanya Pemilik.</summary>
public class FrmPengguna : ThemedForm
{
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, BackgroundColor = Theme.Card
    };
    private readonly Button _btnAdd = new() { Text = "Tambah pengguna", AutoSize = true };
    private readonly Button _btnPin = new() { Text = "Reset PIN", AutoSize = true };
    private readonly Button _btnToggle = new() { Text = "Aktifkan / Nonaktifkan", AutoSize = true };
    private BindingList<User> _items = new();

    public FrmPengguna()
    {
        Text = "Pengguna";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(560, 380);

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 8, 0) };
        top.Controls.AddRange(new Control[] { _btnAdd, _btnPin, _btnToggle });

        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nama", DataPropertyName = "Name", Width = 220 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Peran", DataPropertyName = "Role", Width = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Aktif", DataPropertyName = "IsActive", Width = 70 });
        Controls.Add(_grid);
        Controls.Add(top);
        _grid.BringToFront();

        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _items.Count) return;
            if (_grid.Columns[e.ColumnIndex].DataPropertyName == "IsActive" && e.Value is bool b) { e.Value = b ? "Ya" : "Tidak"; e.FormattingApplied = true; }
            if (!_items[e.RowIndex].IsActive) _grid.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Theme.Disabled;
        };
        _btnAdd.Click += (_, _) => Add();
        _btnPin.Click += (_, _) => ResetPin();
        _btnToggle.Click += (_, _) => Toggle();
        Reload();
    }

    private User? Selected => _grid.CurrentRow?.DataBoundItem as User;

    private void Reload()
    {
        _items = new BindingList<User>(UserService.ListAll());
        _grid.DataSource = _items;
    }

    private void Add()
    {
        using var dlg = new FrmPenggunaEdit(null);
        if (dlg.ShowDialog(this) == DialogResult.OK) Reload();
    }

    private void ResetPin()
    {
        var u = Selected;
        if (u == null) return;
        using var dlg = new FrmPenggunaEdit(u);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            MessageBox.Show($"PIN {u.Name} sudah diganti.", "Pengguna", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void Toggle()
    {
        var u = Selected;
        if (u == null) return;
        try { UserService.SetActive(u.Id, !u.IsActive); Reload(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Pengguna", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}

/// <summary>Dialog pengguna baru (existing == null) atau ganti PIN (existing != null).</summary>
public class FrmPenggunaEdit : ThemedForm
{
    private readonly User? _existing;
    private readonly TextBox _txtName = new() { Width = 260 };
    private readonly ComboBox _cmbRole = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly TextBox _txtPin = new() { Width = 260, UseSystemPasswordChar = true, MaxLength = 8 };
    private readonly TextBox _txtPin2 = new() { Width = 260, UseSystemPasswordChar = true, MaxLength = 8 };
    private readonly Label _lblError = new() { ForeColor = Theme.Error, AutoSize = true, MaximumSize = new Size(260, 0) };

    public FrmPenggunaEdit(User? existing)
    {
        _existing = existing;
        Text = existing == null ? "Pengguna baru" : "Ganti PIN: " + existing.Name;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(300, existing == null ? 330 : 220);

        _cmbRole.Items.AddRange(new object[] { "Kasir", "Pemilik" });
        _cmbRole.SelectedIndex = 0;

        var ok = new Button { Text = "Simpan", Height = 40, Dock = DockStyle.Bottom };
        var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(16) };
        if (existing == null)
        {
            p.Controls.Add(new Label { Text = "Nama", AutoSize = true }); p.Controls.Add(_txtName);
            p.Controls.Add(new Label { Text = "Peran", AutoSize = true, Margin = new Padding(3, 8, 3, 0) }); p.Controls.Add(_cmbRole);
        }
        p.Controls.Add(new Label { Text = "PIN (4-8 angka)", AutoSize = true, Margin = new Padding(3, 8, 3, 0) }); p.Controls.Add(_txtPin);
        p.Controls.Add(new Label { Text = "Ulangi PIN", AutoSize = true, Margin = new Padding(3, 8, 3, 0) }); p.Controls.Add(_txtPin2);
        p.Controls.Add(_lblError);
        Controls.Add(p);
        Controls.Add(ok);
        p.BringToFront();
        AcceptButton = ok;

        ok.Click += (_, _) =>
        {
            if (_txtPin.Text != _txtPin2.Text) { _lblError.Text = "PIN tidak sama."; return; }
            try
            {
                if (_existing == null) UserService.Add(_txtName.Text, _cmbRole.SelectedIndex == 1 ? "PEMILIK" : "KASIR", _txtPin.Text);
                else UserService.ResetPin(_existing.Id, _txtPin.Text);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex) { _lblError.Text = ex.Message; }
        };
        Shown += (_, _) => (existing == null ? _txtName : _txtPin).Focus();
    }
}
