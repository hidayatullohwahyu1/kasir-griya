using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Daftar pelanggan beserta total piutangnya.</summary>
public class FrmPelanggan : ThemedForm
{
    private readonly TextBox _txtSearch = new() { PlaceholderText = "Cari nama / HP", Width = 260 };
    private readonly CheckBox _chkAll = new() { Text = "Tampilkan nonaktif", AutoSize = true, Margin = new Padding(12, 8, 3, 3) };
    private readonly Button _btnAdd = new() { Text = "Tambah", AutoSize = true };
    private readonly Button _btnEdit = new() { Text = "Ubah (Enter)", AutoSize = true };
    private readonly Button _btnToggle = new() { Text = "Nonaktifkan / Aktifkan", AutoSize = true };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, BackgroundColor = Theme.Card
    };
    private BindingList<CustomerRow> _items = new();

    public FrmPelanggan()
    {
        Text = "Pelanggan";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(860, 520);
        KeyPreview = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 8, 0) };
        top.Controls.AddRange(new Control[] { _txtSearch, _chkAll, _btnAdd, _btnEdit, _btnToggle });

        AddCol("Nama", "Name", 240);
        AddCol("No. HP", "Phone", 130);
        AddCol("Alamat", "Address", 230);
        AddCol("Piutang", "Debt", 110, "N0", true);
        AddCol("Aktif", "IsActive", 50);
        Controls.Add(_grid);
        Controls.Add(top);
        _grid.BringToFront();

        _txtSearch.TextChanged += (_, _) => Reload();
        _chkAll.CheckedChanged += (_, _) => Reload();
        _btnAdd.Click += (_, _) => Edit(null);
        _btnEdit.Click += (_, _) => Edit(Selected);
        _btnToggle.Click += (_, _) => Toggle();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Edit(Selected); };
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _items.Count) return;
            if (_items[e.RowIndex].Debt > 0) _grid.Rows[e.RowIndex].DefaultCellStyle.BackColor = Theme.RowBad;
            if (_grid.Columns[e.ColumnIndex].DataPropertyName == "IsActive" && e.Value is bool b) { e.Value = b ? "Ya" : "Tidak"; e.FormattingApplied = true; }
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && _grid.Focused) { Edit(Selected); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) Close();
        };
        Reload();
    }

    private CustomerRow? Selected => _grid.CurrentRow?.DataBoundItem as CustomerRow;

    private void AddCol(string header, string prop, int width, string? format = null, bool right = false)
    {
        var col = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = width, Name = prop };
        if (format != null) col.DefaultCellStyle.Format = format;
        if (right) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns.Add(col);
    }

    private void Reload()
    {
        _items = new BindingList<CustomerRow>(CustomerService.Search(_txtSearch.Text, _chkAll.Checked));
        _grid.DataSource = _items;
    }

    private void Edit(CustomerRow? row)
    {
        using var dlg = new FrmPelangganEdit(row);
        if (dlg.ShowDialog(this) == DialogResult.OK) Reload();
    }

    private void Toggle()
    {
        var c = Selected;
        if (c == null) return;
        try { CustomerService.SetActive(c.Id, !c.IsActive); Reload(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Pelanggan", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
