using KasirATK.Data;
using KasirATK.Forms;
using KasirATK.Services;
using Microsoft.Data.Sqlite;

namespace KasirATK;

static class Program
{
    /// <summary>Diset menu "Ganti pengguna": kembali ke layar login tanpa menutup program.</summary>
    internal static bool RelogRequested;
    internal static bool SkipExitBackup;

    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Error tak terduga: tampilkan pesan ramah + catat ke error.log, jangan sampai program mati mendadak.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportError(e.ExceptionObject as Exception);

        // Dapper: kolom snake_case (pin_hash) dipetakan ke properti PascalCase (PinHash).
        Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;

        try
        {
            Database.EnsureFolders();
            using (Helpers.Perf.Time("migrasi database")) Migrator.Run();
            KasirATK.UI.Theme.Use(SettingsService.Get("theme") == "DARK");   // harus sebelum form dibuat
        }
        catch (Exception ex)
        {
            MessageBox.Show("Database gagal disiapkan:\n\n" + ex.Message,
                "Kasir ATK", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // Setelah mati lampu tidak ada backup penutupan: periksa database dan backup bila backup terakhir sudah lama.
        string? startWarning;
        using (Helpers.Perf.Time("cek & backup saat buka")) startWarning = BackupService.BackupOnStartIfStale();
        Helpers.Perf.Mark("siap tampil login");
        _ = Task.Run(FrmMain.WarmUp);          // dashboard pertama langsung cepat (berjalan saat PIN diketik)
        if (startWarning != null)
            MessageBox.Show(startWarning, "Kasir ATK", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        do
        {
            RelogRequested = false;
            using (var login = new FrmLogin())
            {
                if (login.ShowDialog() != DialogResult.OK) return;
            }
            Application.Run(new FrmMain());
        } while (RelogRequested);

        // Setelah aplikasi ditutup: backup otomatis (lokal + media kedua) lalu lepas koneksi.
        // Dilewati saat restart karena restore data (jangan menimpa kondisi hasil pemulihan).
        if (!SkipExitBackup) BackupService.RunAll("tutup");

        SqliteConnection.ClearAllPools();
    }

    private static bool _reporting;

    private static void ReportError(Exception? ex)
    {
        if (_reporting || ex == null) return;
        _reporting = true;
        try
        {
            try
            {
                File.AppendAllText(Path.Combine(Database.DataDir, "error.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n\r\n");
            }
            catch { /* log gagal tidak boleh membuat error baru */ }

            MessageBox.Show("Terjadi kesalahan:\n\n" + ex.Message +
                "\n\nData yang sudah disimpan tetap aman. Rincian teknis dicatat di error.log (folder data aplikasi). " +
                "Jika berulang, kirim file itu ke pengembang.",
                "Kasir ATK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { _reporting = false; }
    }
}
