using KasirATK.UI;
using System.Diagnostics;
using KasirATK.Data;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Pengaturan toko, struk, stok, backup/restore, dan akses ke pengelolaan pengguna. Hanya Pemilik.</summary>
public class FrmPengaturan : ThemedForm
{
    // Toko
    private readonly TextBox _txtName = new() { Width = 360 };
    private readonly TextBox _txtAddress = new() { Width = 360 };
    private readonly TextBox _txtPhone = new() { Width = 360 };
    private readonly TextBox _txtFooter = new() { Width = 360 };
    private readonly TextBox _txtPrefix = new() { Width = 120, MaxLength = 6 };
    // Struk
    private readonly ComboBox _cmbWidth = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly ComboBox _cmbPrinter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360 };
    private readonly CheckBox _chkLock = new() { Text = "Kunci printer nota (layar nota tidak bisa mengganti printer)", AutoSize = true };
    private readonly CheckBox _chkAuto = new() { Text = "Cetak nota otomatis setelah transaksi tersimpan", AutoSize = true };
    private readonly Button _btnTest = new() { Text = "Tes cetak", AutoSize = true };
    // Stok
    private readonly CheckBox _chkNegative = new() { Text = "Izinkan menjual walau stok kurang (stok jadi minus)", AutoSize = true };
    // Backup
    private readonly TextBox _txtDir2 = new() { Width = 300 };
    private readonly Button _btnBrowse = new() { Text = "Pilih folder...", AutoSize = true };
    private readonly Button _btnBackupNow = new() { Text = "Backup sekarang", AutoSize = true };
    private readonly Button _btnRestore = new() { Text = "Pulihkan dari berkas...", AutoSize = true };
    private readonly Button _btnOpenDir = new() { Text = "Buka folder backup", AutoSize = true };
    private readonly Label _lblBackupInfo = new() { AutoSize = true, MaximumSize = new Size(500, 0) };

    // Tampilan
    private readonly ComboBox _cmbTheme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };

    public bool RestartRequested { get; private set; }

    public FrmPengaturan()
    {
        Text = "Pengaturan";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(560, 470);

        _cmbTheme.Items.AddRange(new object[] { "Terang", "Gelap" });
        _cmbWidth.Items.AddRange(new object[] { "58 mm (32 karakter)", "80 mm (48 karakter)" });
        _cmbPrinter.Items.Add("(Printer default Windows)");
        foreach (var p in ReceiptService.InstalledPrinters()) _cmbPrinter.Items.Add(p);

        // Tab dibuat sendiri (bukan TabControl bawaan) supaya warnanya mengikuti tema terang/gelap.
        var strip = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(10, 8, 10, 0), WrapContents = false, BackColor = Theme.Card, Tag = "ui" };
        var host = new Panel { Dock = DockStyle.Fill, Tag = "ui", BackColor = Theme.Bg };
        var pages = new[] { TabToko(), TabStruk(), TabStok(), TabTampilan(), TabBackup() };
        var tabButtons = new List<Button>();
        void ShowTab(int index)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Visible = i == index;
                UiKit.StyleButton(tabButtons[i], i == index ? BtnKind.Primary : BtnKind.Secondary);
            }
        }
        for (int i = 0; i < pages.Length; i++)
        {
            int idx = i;
            var tb = new Button { Text = pages[i].Name, Size = new Size(96, 34), Font = Theme.BodyBold, TabStop = false };
            tb.Click += (_, _) => ShowTab(idx);
            tabButtons.Add(tb);
            strip.Controls.Add(tb);
            pages[i].Dock = DockStyle.Fill;
            host.Controls.Add(pages[i]);
        }
        ShowTab(0);

        var save = new Button { Text = "Simpan pengaturan", Height = 40, Dock = DockStyle.Bottom };
        var users = new Button { Text = "Kelola pengguna...", Height = 36, Dock = DockStyle.Bottom };
        Controls.Add(host);
        Controls.Add(strip);
        Controls.Add(users);
        Controls.Add(save);
        host.BringToFront();

        Load_();
        save.Click += (_, _) => OnSave();
        users.Click += (_, _) => { using var f = new FrmPengguna(); f.ShowDialog(this); };
        _btnTest.Click += (_, _) => TestPrint();
        _btnBrowse.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { Description = "Pilih folder backup kedua (flashdisk atau folder Google Drive)" };
            if (dlg.ShowDialog(this) == DialogResult.OK) _txtDir2.Text = dlg.SelectedPath;
        };
        _btnBackupNow.Click += (_, _) => BackupNow();
        _btnRestore.Click += (_, _) => Restore();
        _btnOpenDir.Click += (_, _) =>
        {
            Database.EnsureFolders();
            Process.Start(new ProcessStartInfo(Database.BackupDir) { UseShellExecute = true });
        };
    }

    private static Panel Page(string title, params Control[] controls)
    {
        var flow = new FlowLayoutPanel
        {
            Name = title, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(14), AutoScroll = true
        };
        flow.Controls.AddRange(controls);
        return flow;
    }

    private static Label L(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(3, 10, 3, 0) };

    private Panel TabToko() => Page("Toko",
        L("Nama toko (dicetak di nota)"), _txtName, L("Alamat"), _txtAddress, L("Telepon"), _txtPhone,
        L("Tulisan di bawah nota"), _txtFooter,
        L("Awalan nomor nota (huruf/angka, mis. INV). Berlaku untuk nota BARU."), _txtPrefix);

    private Panel TabStruk() => Page("Struk",
        L("Lebar kertas"), _cmbWidth, L("Printer nota (pilih printer thermal, mis. POS-58)"), _cmbPrinter, _chkLock,
        new Label { Height = 4 }, _chkAuto,
        new Label { Height = 8 }, _btnTest,
        new Label { AutoSize = true, ForeColor = Theme.TextMuted, Margin = new Padding(3, 12, 3, 0), MaximumSize = new Size(480, 0),
            Text = "Pasang driver printer thermal dari Windows lebih dulu. Cetak gagal tidak pernah membatalkan transaksi." });

    private Panel TabStok() => Page("Stok", _chkNegative,
        new Label { AutoSize = true, ForeColor = Theme.TextMuted, Margin = new Padding(3, 12, 3, 0), MaximumSize = new Size(480, 0),
            Text = "Disarankan dimatikan: kasir akan diperingatkan bila stok kurang. Pemilik tetap bisa memaksa menyimpan." });

    private Panel TabTampilan() => Page("Tampilan",
        L("Tema warna"), _cmbTheme,
        new Label { AutoSize = true, ForeColor = Theme.TextMuted, Margin = new Padding(3, 12, 3, 0), MaximumSize = new Size(480, 0),
            Text = "Terang: latar putih (nyaman di ruangan terang). Gelap: latar gelap (nyaman di malam hari). " +
                   "Tema baru dipakai setelah aplikasi dimulai ulang; Anda akan ditanya saat menekan Simpan." });

    private Panel TabBackup() => Page("Backup",
        L("Folder backup kedua (flashdisk / folder yang disinkronkan Google Drive)"), _txtDir2, _btnBrowse,
        new Label { Height = 6 }, _btnBackupNow, _btnRestore, _btnOpenDir, _lblBackupInfo);

    private void Load_()
    {
        _cmbTheme.SelectedIndex = Theme.IsDark ? 1 : 0;
        _txtName.Text = SettingsService.Get("store_name") ?? "";
        _txtAddress.Text = SettingsService.Get("store_address") ?? "";
        _txtPhone.Text = SettingsService.Get("store_phone") ?? "";
        _txtFooter.Text = SettingsService.Get("receipt_footer") ?? "";
        _txtPrefix.Text = SettingsService.Get("invoice_prefix") ?? "INV";
        _cmbWidth.SelectedIndex = SettingsService.Get("receipt_width_mm") == "80" ? 1 : 0;
        _chkAuto.Checked = SettingsService.Get("auto_print_receipt") == "1";
        var printer = SettingsService.Get("printer_name") ?? "";
        var idx = printer.Length == 0 ? 0 : _cmbPrinter.Items.IndexOf(printer);
        // Printer tersimpan tetapi sedang tidak terpasang (kabel/driver): tetap tampil agar tidak terhapus saat Simpan.
        if (idx < 0 && printer.Length > 0) idx = _cmbPrinter.Items.Add(printer);
        _cmbPrinter.SelectedIndex = idx < 0 ? 0 : idx;
        _chkLock.Checked = SettingsService.Get("printer_locked") == "1";
        _chkNegative.Checked = SettingsService.Get("allow_negative_stock") == "1";
        _txtDir2.Text = SettingsService.Get("backup_dir2") ?? "";
        RefreshBackupInfo();
    }

    private void RefreshBackupInfo()
    {
        var last = SettingsService.Get("last_backup2");
        _lblBackupInfo.Text = $"\nFolder backup lokal: {Database.BackupDir}\n" +
                              $"Backup ke media kedua terakhir: {(string.IsNullOrWhiteSpace(last) ? "belum pernah" : last)}\n" +
                              (BackupService.Reminder() is { } r ? "\nPERINGATAN: " + r : "");
    }

    private void OnSave()
    {
        bool wantDark = _cmbTheme.SelectedIndex == 1;
        if (!SaveAll()) return;
        if (wantDark == Theme.IsDark) return;

        SettingsService.Set("theme", wantDark ? "DARK" : "LIGHT");
        if (!Dialog.Confirm(this, "Tema tampilan", "Tema " + (wantDark ? "Gelap" : "Terang") + " dipakai setelah aplikasi dimulai ulang.\n\nMulai ulang sekarang?", "Ya", "Tidak", DialogKind.Question)) return;
        RestartRequested = true;
        DialogResult = DialogResult.OK;
        Close();
    }

    private bool SaveAll()
    {
        var prefix = _txtPrefix.Text.Trim();
        if (prefix.Length == 0 || !prefix.All(char.IsLetterOrDigit))
        {
            Dialog.Info(this, "Pengaturan", "Awalan nomor nota hanya boleh huruf/angka (1-6 karakter).", DialogKind.Info);
            return false;
        }
        if (_txtName.Text.Trim().Length == 0) { Dialog.Info(this, "Pengaturan", "Nama toko wajib diisi.", DialogKind.Info); return false; }
        if (_chkLock.Checked && _cmbPrinter.SelectedIndex <= 0)
        {
            Dialog.Info(this, "Pengaturan", "Untuk mengunci printer nota, pilih printernya dulu (mis. POS-58), bukan \"Printer default Windows\".", DialogKind.Info);
            return false;
        }

        SettingsService.Set("store_name", _txtName.Text.Trim());
        SettingsService.Set("store_address", _txtAddress.Text.Trim());
        SettingsService.Set("store_phone", _txtPhone.Text.Trim());
        SettingsService.Set("receipt_footer", _txtFooter.Text.Trim());
        SettingsService.Set("invoice_prefix", prefix.ToUpperInvariant());
        SettingsService.Set("receipt_width_mm", _cmbWidth.SelectedIndex == 1 ? "80" : "58");
        SettingsService.Set("auto_print_receipt", _chkAuto.Checked ? "1" : "0");
        SettingsService.Set("printer_name", _cmbPrinter.SelectedIndex <= 0 ? "" : _cmbPrinter.SelectedItem!.ToString()!);
        SettingsService.Set("printer_locked", _chkLock.Checked ? "1" : "0");
        SettingsService.Set("allow_negative_stock", _chkNegative.Checked ? "1" : "0");
        SettingsService.Set("backup_dir2", _txtDir2.Text.Trim());
        RefreshBackupInfo();
        Dialog.Info(this, "Pengaturan", "Pengaturan tersimpan.", DialogKind.Info);
        return true;
    }

    private void TestPrint()
    {
        // Tes memakai nilai yang sedang dipilih di layar: simpan dulu agar sama dengan yang akan dipakai.
        if (!SaveQuiet()) return;
        try
        {
            var printer = ReceiptService.Print(ReceiptService.BuildSample());
            Dialog.Info(this, "Tes cetak", ReceiptService.SentMessage(printer), DialogKind.Info);
        }
        catch (Exception ex) { Dialog.Info(this, "Tes cetak", "Gagal mencetak:\n" + ex.Message, DialogKind.Warning); }
    }

    private bool SaveQuiet()
    {
        SettingsService.Set("receipt_width_mm", _cmbWidth.SelectedIndex == 1 ? "80" : "58");
        SettingsService.Set("printer_name", _cmbPrinter.SelectedIndex <= 0 ? "" : _cmbPrinter.SelectedItem!.ToString()!);
        return true;
    }

    private void BackupNow()
    {
        SettingsService.Set("backup_dir2", _txtDir2.Text.Trim());
        var file = BackupService.RunAll("manual");
        RefreshBackupInfo();
        if (file == null) { Dialog.Info(this, "Backup", BackupService.LastWarning ?? "Backup gagal.", DialogKind.Error); return; }
        Dialog.Info(this, "Backup", "Backup tersimpan:\n" + file + (BackupService.LastWarning != null ? "\n\n" + BackupService.LastWarning : SecondOk()), DialogKind.Info);
    }

    private string SecondOk() => BackupService.SecondDir.Length > 0 ? "\n\nSalinan ke media kedua: berhasil." : "";

    private void Restore()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Pilih berkas backup", Filter = "Backup Kasir ATK (*.db)|*.db", InitialDirectory = Database.BackupDir
        };
        if (!Directory.Exists(Database.BackupDir)) dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        if (!Dialog.Confirm(this, "Pulihkan data", "PULIHKAN dari:\n" + dlg.FileName + "\n\nSemua data sekarang akan DIGANTI dengan isi backup itu (kondisi sekarang dibackup dulu).\n" +
                "Transaksi setelah waktu backup akan hilang.\n\nAplikasi akan dimulai ulang. Lanjutkan?", "Ya", "Tidak", DialogKind.Danger)) return;
        try
        {
            BackupService.Restore(dlg.FileName);
            RestartRequested = true;
            Dialog.Info(this, "Pulihkan data", "Data dipulihkan. Aplikasi akan dimulai ulang.", DialogKind.Info);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            Dialog.Info(this, "Pulihkan data", "Pemulihan dibatalkan, data sekarang tidak berubah.\n\n" + ex.Message, DialogKind.Warning);
        }
    }
}
