using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>
/// Stok opname: hitung fisik barang lalu isi kolom "Hitung fisik". Yang dikosongkan tidak diubah.
/// Saat disimpan, stok disetel menjadi angka hitungan dan selisihnya tercatat.
/// </summary>
public class FrmOpname : ThemedForm
{
    private readonly List<OpnameRow> _all;
    private readonly TextBox _txtSearch = new() { PlaceholderText = "Cari nama / kode (Ctrl+F)", Width = 260 };
    private readonly CheckBox _chkOnlyCounted = new() { Text = "Hanya yang sudah dihitung", AutoSize = true, Margin = new Padding(12, 8, 3, 3) };
    private readonly Button _btnSave = new() { Text = "Simpan hasil opname", AutoSize = true };
    private readonly Label _lblInfo = new() { Dock = DockStyle.Bottom, Height = 28, Padding = new Padding(8, 6, 0, 0), ForeColor = Theme.TextMuted };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false,
        BackgroundColor = Theme.Card, Font = new Font("Segoe UI", 11)
    };

    public FrmOpname()
    {
        Text = "Stok Opname";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(960, 600);
        KeyPreview = true;

        _all = StockService.LoadOpnameRows();

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 8, 8, 0) };
        top.Controls.AddRange(new Control[] { _txtSearch, _chkOnlyCounted, _btnSave });

        AddCol("Kode", "Sku", 100, false);
        AddCol("Nama barang", "Name", 320, false);
        AddCol("Satuan", "BaseUnit", 80, false);
        AddCol("Stok sistem", "SystemStock", 100, false, "N0", true);
        AddCol("Hitung fisik", "Counted", 110, true, "N0", true);
        AddCol("Selisih", "Difference", 90, false, "+#,##0;-#,##0;0", true);
        _grid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        _grid.RowTemplate.Height = 30;

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(_lblInfo);
        _grid.BringToFront();

        _txtSearch.TextChanged += (_, _) => ApplyFilter();
        _chkOnlyCounted.CheckedChanged += (_, _) => ApplyFilter();
        _btnSave.Click += (_, _) => SaveOpname();
        _grid.CellEndEdit += (_, _) => { _grid.Refresh(); UpdateInfo(); };
        _grid.DataError += (_, e) => { e.ThrowException = false; _grid.CancelEdit(); _lblInfo.Text = "Isi hasil hitung dengan angka (kosongkan jika tidak dihitung)."; };
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].DataBoundItem is not OpnameRow r) return;
            var d = r.Difference;
            _grid.Rows[e.RowIndex].DefaultCellStyle.BackColor =
                d == null ? Theme.Card : d == 0 ? Theme.RowGood : d < 0 ? Theme.RowBad : Theme.RowWarn;
        };
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.F) { _txtSearch.Focus(); e.Handled = true; }
            else if (e.KeyCode == Keys.Escape) Close();
        };
        FormClosing += (_, e) =>
        {
            if (_all.Any(r => r.Counted.HasValue) &&
                MessageBox.Show("Ada hasil hitung yang belum disimpan. Tutup dan buang?", "Opname",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
        };

        ApplyFilter();
    }

    private void AddCol(string header, string prop, int width, bool editable, string? format = null, bool right = false)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = width, ReadOnly = !editable };
        if (format != null) c.DefaultCellStyle.Format = format;
        if (right) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        if (editable) c.DefaultCellStyle.BackColor = Theme.RowWarn;
        _grid.Columns.Add(c);
    }

    private void ApplyFilter()
    {
        var q = _txtSearch.Text.Trim();
        var view = _all.Where(r =>
            (q.Length == 0 || r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || r.Sku.Contains(q, StringComparison.OrdinalIgnoreCase)) &&
            (!_chkOnlyCounted.Checked || r.Counted.HasValue)).ToList();
        _grid.DataSource = new BindingList<OpnameRow>(view);
        UpdateInfo();
    }

    private void UpdateInfo()
    {
        var counted = _all.Where(r => r.Counted.HasValue).ToList();
        var diff = counted.Count(r => r.Difference != 0);
        _lblInfo.Text = $"{_all.Count} barang  |  sudah dihitung {counted.Count}  |  berbeda dengan sistem {diff}";
    }

    private void SaveOpname()
    {
        if (_grid.IsCurrentCellInEditMode) _grid.EndEdit();
        var counted = _all.Where(r => r.Counted.HasValue).ToList();
        if (counted.Count == 0) { MessageBox.Show("Belum ada hasil hitung yang diisi.", "Opname"); return; }

        var diffs = counted.Where(r => r.Difference != 0).ToList();
        var preview = string.Join("\n", diffs.Take(10).Select(r => $"- {r.Name}: {r.SystemStock:N0} menjadi {r.Counted:N0} ({r.Difference:+#,##0;-#,##0})"));
        if (diffs.Count > 10) preview += $"\n... dan {diffs.Count - 10} lainnya";

        var msg = diffs.Count == 0
            ? $"{counted.Count} barang dihitung dan semuanya sama dengan sistem. Simpan sebagai bukti opname?"
            : $"{diffs.Count} dari {counted.Count} barang berbeda dan stoknya akan disesuaikan:\n\n{preview}\n\nLanjutkan?";
        if (MessageBox.Show(msg, "Konfirmasi opname", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        var note = InputBox.Show(this, "Catatan opname", "Catatan (mis. alasan selisih):", "Stok opname " + DateTime.Today.ToString("dd/MM/yyyy"));
        if (note == null) return;

        try
        {
            var n = StockService.SaveOpname(counted, note.Trim(), AuthService.CurrentUser!.Id);
            MessageBox.Show($"Opname tersimpan. {n} barang disesuaikan.", "Opname", MessageBoxButtons.OK, MessageBoxIcon.Information);
            foreach (var r in _all) r.Counted = null;
            var fresh = StockService.LoadOpnameRows().ToDictionary(r => r.ProductId);
            foreach (var r in _all) if (fresh.TryGetValue(r.ProductId, out var f)) r.SystemStock = f.SystemStock;
            ApplyFilter();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Opname GAGAL disimpan. Tidak ada data yang berubah.\n\n" + ex.Message, "Opname", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
