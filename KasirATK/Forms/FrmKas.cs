using KasirATK.UI;
using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Kas harian: buka kas, tutup kas, tambah uang ke laci, riwayat dan selisih.</summary>
public class FrmKas : ThemedForm
{
    private readonly Label _lblStatus = new() { Dock = DockStyle.Top, Height = 92, Font = new Font("Segoe UI", 12), Padding = new Padding(12, 8, 8, 0) };
    private readonly Button _btnOpen = new() { Text = "Buka kas", AutoSize = true };
    private readonly Button _btnClose = new() { Text = "Tutup kas", AutoSize = true };
    private readonly Button _btnAddCash = new() { Text = "Tambah uang ke laci", AutoSize = true };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        RowHeadersVisible = false, BackgroundColor = Theme.Card
    };
    private BindingList<ShiftRow> _items = new();

    public FrmKas()
    {
        Text = "Kas harian";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 520);
        KeyPreview = true;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 8, 0) };
        top.Controls.AddRange(new Control[] { _btnOpen, _btnClose, _btnAddCash });

        AddCol("Buka", "OpenedAt", 140);
        AddCol("Tutup", "ClosedAt", 140);
        AddCol("Dibuka oleh", "OpenedByName", 110);
        AddCol("Kas awal", "OpeningCash", 90, "N0", true);
        AddCol("Seharusnya", "ExpectedCash", 100, "N0", true);
        AddCol("Dihitung", "CountedCash", 100, "N0", true);
        AddCol("Selisih", "Difference", 90, "N0", true);
        AddCol("Catatan", "Note", 200);

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(_lblStatus);
        _grid.BringToFront();

        _btnOpen.Click += (_, _) => OpenShift();
        _btnClose.Click += (_, _) => CloseShift();
        _btnAddCash.Click += (_, _) => AddCash();
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _items.Count) return;
            var s = _items[e.RowIndex];
            if (s.Difference is long d && d != 0) _grid.Rows[e.RowIndex].DefaultCellStyle.BackColor = d < 0 ? Theme.RowBad : Theme.RowWarn;
        };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Reload();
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
        var open = CashService.GetOpenShift();
        if (open == null)
        {
            _lblStatus.Text = "KAS BELUM DIBUKA.\nBuka kas di awal hari: hitung uang receh di laci, lalu ketik jumlahnya.";
            _lblStatus.ForeColor = Theme.Error;
        }
        else
        {
            var b = CashService.Compute(open.OpeningCash, open.OpenedAt, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            _lblStatus.Text = $"KAS TERBUKA sejak {open.OpenedAt} oleh {open.OpenedByName}\n" +
                              $"Kas awal {CurrencyHelper.Format(b.Opening)}  +  tunai masuk {CurrencyHelper.Format(b.CashPayments)}  -  pengeluaran {CurrencyHelper.Format(b.CashExpenses)}\n" +
                              $"Seharusnya ada di laci sekarang: {CurrencyHelper.Format(b.Expected)}";
            _lblStatus.ForeColor = Theme.Ok;
        }
        _btnOpen.Enabled = open == null;
        _btnClose.Enabled = open != null;
        _btnAddCash.Enabled = open != null;

        _items = new BindingList<ShiftRow>(CashService.ListShifts(DateTime.Today.AddDays(-60), DateTime.Today));
        _grid.DataSource = _items;
    }

    private void OpenShift()
    {
        var text = InputBox.Show(this, "Buka kas", "Uang di laci saat ini (kas awal, Rp). Boleh 0.", "0");
        if (text == null) return;
        if (!CurrencyHelper.TryParse(text, out var amount)) { MessageBox.Show("Jumlah harus angka.", "Kas"); return; }
        try { CashService.Open(amount, AuthService.CurrentUser!.Id); Reload(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Kas", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void CloseShift()
    {
        var open = CashService.GetOpenShift();
        if (open == null) return;
        using var dlg = new FrmTutupKas(open);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var d = dlg.Difference;
        MessageBox.Show(d == 0 ? "Kas ditutup. Uang PAS." :
                        d > 0 ? $"Kas ditutup. Uang LEBIH {CurrencyHelper.Format(d)}." : $"Kas ditutup. Uang KURANG {CurrencyHelper.Format(-d)}.",
                        "Tutup kas", MessageBoxButtons.OK, d == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        if (BackupService.LastWarning != null)
            MessageBox.Show(BackupService.LastWarning + "\n\nColokkan flashdisk lalu klik Backup di menu utama.", "Backup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Reload();
    }

    private void AddCash()
    {
        var text = InputBox.Show(this, "Tambah uang ke laci", "Jumlah uang yang dimasukkan ke laci (mis. tukar receh, modal tambahan), Rp:");
        if (text == null) return;
        if (!CurrencyHelper.TryParse(text, out var amount) || amount <= 0) { MessageBox.Show("Jumlah harus angka lebih dari 0.", "Kas"); return; }
        var note = InputBox.Show(this, "Tambah uang ke laci", "Keterangan (boleh kosong):");
        try { ExpenseService.AddCashIn(amount, note, AuthService.CurrentUser!.Id); Reload(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Kas", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
