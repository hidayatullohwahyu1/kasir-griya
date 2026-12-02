using KasirATK.UI;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Pratinjau nota + tombol cetak. Dipakai untuk cetak ulang (F11 di Kasir, tombol di Riwayat).</summary>
public class FrmStruk : ThemedForm
{
    private readonly List<string> _lines;
    private readonly TextBox _txt = new()
    {
        Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, Font = new Font("Consolas", 10),
        ScrollBars = ScrollBars.Vertical, BackColor = Color.White, ForeColor = Color.Black, WordWrap = false
    };
    private readonly Button _btnPrint = new() { Text = "Cetak (Enter)", AutoSize = true, Height = 36 };
    private readonly Button _btnSave = new() { Text = "Simpan teks", AutoSize = true, Height = 36 };
    private readonly Button _btnClose = new() { Text = "Tutup (Esc)", AutoSize = true, Height = 36 };
    private readonly ComboBox _cmbPrinter = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly bool _locked;

    public FrmStruk(long saleId)
    {
        Text = "Nota";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 560);
        KeyPreview = true;

        try { _lines = ReceiptService.Build(saleId); }
        catch (Exception ex) { _lines = new List<string> { "Gagal menyusun nota:", ex.Message }; _btnPrint.Enabled = false; }
        _txt.Text = string.Join(Environment.NewLine, _lines);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, Padding = new Padding(8, 6, 8, 0) };
        bar.Controls.AddRange(new Control[] { _btnPrint, _btnSave, _btnClose });

        // Pilihan printer: awalnya printer nota dari Pengaturan (atau default Windows). Ganti di sini = dipakai seterusnya.
        var printerBar = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 40, ColumnCount = 2, Padding = new Padding(8, 6, 8, 0) };
        printerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));
        printerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _locked = ReceiptService.IsPrinterLocked;
        printerBar.Controls.Add(new Label { Text = "Printer:", AutoSize = true, Anchor = AnchorStyles.Left });
        _cmbPrinter.Dock = DockStyle.Fill;
        printerBar.Controls.Add(_cmbPrinter);
        var current = ReceiptService.CurrentPrinter();
        if (_locked)
        {
            // Terkunci: hanya printer nota dari Pengaturan (diganti oleh pemilik di Pengaturan).
            _cmbPrinter.Items.Add(current);
            _cmbPrinter.SelectedIndex = 0;
            _cmbPrinter.Enabled = false;
            var tip = new ToolTip();
            tip.SetToolTip(printerBar, "Printer nota dikunci. Pemilik bisa menggantinya di Pengaturan > Struk.");
            printerBar.Controls[0].Text = "Printer (dikunci):";
            printerBar.ColumnStyles[0].Width = 120;
        }
        else
        {
            var printers = ReceiptService.InstalledPrinters();
            _cmbPrinter.Items.AddRange(printers);
            var idx = Array.FindIndex(printers, p => string.Equals(p, current, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) _cmbPrinter.SelectedIndex = idx;
            else if (printers.Length > 0) _cmbPrinter.SelectedIndex = 0;
        }

        Controls.Add(_txt);
        Controls.Add(printerBar);
        Controls.Add(bar);
        _txt.BringToFront();
        AcceptButton = _btnPrint;
        CancelButton = _btnClose;

        _btnPrint.Click += (_, _) => PrintNow();
        _btnClose.Click += (_, _) => Close();
        _btnSave.Click += (_, _) =>
        {
            using var dlg = new SaveFileDialog { Filter = "Teks (*.txt)|*.txt", FileName = "nota.txt" };
            if (dlg.ShowDialog(this) == DialogResult.OK) File.WriteAllLines(dlg.FileName, _lines);
        };
        Shown += (_, _) => { _btnPrint.Focus(); _txt.Select(0, 0); };
    }

    private void PrintNow()
    {
        if (_cmbPrinter.SelectedItem is not string chosen)
        {
            Dialog.Info(this, "Cetak nota", "Belum ada printer terpasang di Windows.", DialogKind.Warning);
            return;
        }

        string printer;
        try { printer = ReceiptService.Print(_lines, chosen); }
        catch (Exception ex)
        {
            Dialog.Info(this, "Cetak nota", "Gagal mencetak. Transaksi tetap tersimpan.\n\n" + ex.Message, DialogKind.Warning);
            return;
        }

        // Printer yang dipilih di sini menjadi printer nota seterusnya (juga untuk cetak otomatis).
        var note = "";
        if (!_locked && !string.Equals(chosen, ReceiptService.CurrentPrinter(), StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(SettingsService.Get("printer_name")))
        {
            SettingsService.Set("printer_name", chosen);
            note = $"\n\nPrinter \"{chosen}\" sekarang menjadi printer nota (bisa diubah di Pengaturan).";
        }
        Dialog.Info(this, "Cetak nota", ReceiptService.SentMessage(printer) + note, DialogKind.Info);
    }

    /// <summary>
    /// Cetak langsung tanpa pratinjau (untuk cetak otomatis). Kegagalan dilaporkan dengan kotak pesan, tidak membatalkan apa pun.
    /// Berhasil: mengembalikan nama printer (pemanggil cukup menampilkan keterangan singkat, tanpa kotak pesan). Gagal: null.
    /// </summary>
    public static string? TryPrint(IWin32Window? owner, long saleId)
    {
        try { return ReceiptService.PrintSale(saleId); }
        catch (Exception ex)
        {
            Dialog.Info(owner, "Cetak nota", "Nota tersimpan, tetapi gagal dicetak:\n" + ex.Message + "\n\nCetak ulang dengan F11 (Kasir) atau dari menu Riwayat.", DialogKind.Warning);
            return null;
        }
    }
}
