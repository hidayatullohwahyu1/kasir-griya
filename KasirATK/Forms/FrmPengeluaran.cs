using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Catat dan lihat pengeluaran (listrik, toner, gaji, beli stok dari kas, dll).</summary>
public class FrmPengeluaran : ThemedForm
{
    private readonly ComboBox _cmbCategory = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 170 };
    private readonly TextBox _txtDesc = new() { Width = 220, PlaceholderText = "Keterangan" };
    private readonly TextBox _txtAmount = new() { Width = 110, TextAlign = HorizontalAlignment.Right, PlaceholderText = "Jumlah Rp" };
    private readonly CheckBox _chkCash = new() { Text = "Dari laci kas", Checked = true, AutoSize = true, Margin = new Padding(6, 6, 6, 0) };
    private readonly Button _btnSave = new() { Text = "Simpan", AutoSize = true };
    private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly Button _btnDelete = new() { Text = "Hapus baris (Pemilik)", AutoSize = true };
    private readonly Label _lblStatus = new() { Dock = DockStyle.Bottom, Height = 28, Padding = new Padding(8, 6, 0, 0), Font = new Font("Segoe UI", 10, FontStyle.Bold) };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, BackgroundColor = Theme.Card
    };
    private BindingList<ExpenseRow> _items = new();

    public FrmPengeluaran()
    {
        Text = "Pengeluaran";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(940, 540);
        KeyPreview = true;

        _cmbCategory.Items.AddRange(ExpenseService.Categories);
        _cmbCategory.SelectedIndex = 0;
        _dtFrom.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        _dtTo.Value = DateTime.Today;

        var add = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 8, 0), BackColor = Color.WhiteSmoke };
        add.Controls.AddRange(new Control[] { _cmbCategory, _txtDesc, _txtAmount, _chkCash, _btnSave });

        var filter = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 8, 0) };
        filter.Controls.AddRange(new Control[]
        {
            new Label { Text = "Lihat dari", AutoSize = true, Margin = new Padding(3, 8, 3, 0) }, _dtFrom,
            new Label { Text = "sampai", AutoSize = true, Margin = new Padding(3, 8, 3, 0) }, _dtTo, _btnDelete
        });

        AddCol("Waktu", "ExpenseDate", 140);
        AddCol("Kategori", "Category", 150);
        AddCol("Keterangan", "Description", 300);
        AddCol("Jumlah", "Amount", 100, "N0", true);
        AddCol("Dari laci", "FromCash", 70);
        AddCol("Dicatat oleh", "CreatedByName", 110);

        Controls.Add(_grid);
        Controls.Add(filter);
        Controls.Add(add);
        Controls.Add(_lblStatus);
        _grid.BringToFront();

        _btnDelete.Visible = AuthService.CurrentUser?.IsOwner == true;
        _btnSave.Click += (_, _) => Save();
        _btnDelete.Click += (_, _) => Delete();
        _dtFrom.ValueChanged += (_, _) => Reload();
        _dtTo.ValueChanged += (_, _) => Reload();
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _items.Count) return;
            if (_grid.Columns[e.ColumnIndex].DataPropertyName == "FromCash" && e.Value is bool b) { e.Value = b ? "Ya" : "Tidak"; e.FormattingApplied = true; }
            if (!ExpenseService.IsOperating(_items[e.RowIndex].Category)) _grid.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Theme.TextMuted;
        };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Reload();
        Shown += (_, _) => _txtAmount.Focus();
    }

    private void AddCol(string header, string prop, int width, string? format = null, bool right = false)
    {
        var col = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = width, Name = prop };
        if (format != null) col.DefaultCellStyle.Format = format;
        if (right) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns.Add(col);
    }

    private void Reload()
    {
        _items = new BindingList<ExpenseRow>(ExpenseService.List(_dtFrom.Value.Date, _dtTo.Value.Date));
        _grid.DataSource = _items;
        var oper = _items.Where(x => ExpenseService.IsOperating(x.Category)).Sum(x => x.Amount);
        var other = _items.Where(x => !ExpenseService.IsOperating(x.Category)).Sum(x => x.Amount);
        _lblStatus.Text = $"Biaya operasional (masuk hitungan laba): {CurrencyHelper.Format(oper)}     " +
                          $"Non-operasional (beli stok / ambil kas / tambah kas): {CurrencyHelper.Format(other)}";
    }

    private void Save()
    {
        if (!CurrencyHelper.TryParse(_txtAmount.Text, out var amount)) { MessageBox.Show("Jumlah harus angka.", "Pengeluaran"); return; }
        try
        {
            ExpenseService.Add(_cmbCategory.Text, _txtDesc.Text, amount, _chkCash.Checked, AuthService.CurrentUser!.Id);
            _txtAmount.Clear(); _txtDesc.Clear();
            if (_dtTo.Value.Date < DateTime.Today) _dtTo.Value = DateTime.Today; else Reload();
            _txtAmount.Focus();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Pengeluaran", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void Delete()
    {
        if (_grid.CurrentRow?.DataBoundItem is not ExpenseRow row) return;
        if (MessageBox.Show($"Hapus pengeluaran \"{row.Category}\" {CurrencyHelper.Format(row.Amount)}?", "Hapus",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { ExpenseService.Delete(row.Id); Reload(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Pengeluaran", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
