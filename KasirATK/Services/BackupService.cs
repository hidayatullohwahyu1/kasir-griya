using Microsoft.Data.Sqlite;
using KasirATK.Data;

namespace KasirATK.Services;

/// <summary>Backup ke folder lokal + folder kedua (flashdisk / folder sinkron Google Drive), pengingat, dan restore.</summary>
public static class BackupService
{
    public const int ReminderDays = 3;

    /// <summary>Pesan peringatan dari backup terakhir (mis. flashdisk tidak terpasang). Null bila semua berhasil.</summary>
    public static string? LastWarning { get; private set; }

    public static string SecondDir => (SettingsService.Get("backup_dir2") ?? "").Trim();

    /// <summary>
    /// Backup lokal, lalu salin ke folder kedua bila diatur. Tidak pernah melempar error:
    /// kegagalan dicatat di LastWarning supaya penutupan kas / aplikasi tidak terhalang.
    /// Mengembalikan berkas backup lokal (atau null bila gagal total).
    /// </summary>
    public static string? RunAll(string label)
    {
        LastWarning = null;
        string? local = null;
        try
        {
            local = Database.BackupNow(label);
            Database.PruneBackups();
        }
        catch (Exception ex)
        {
            LastWarning = "Backup lokal GAGAL: " + ex.Message;
            return null;
        }

        var second = SecondDir;
        if (second.Length == 0) return local;

        try
        {
            if (!Directory.Exists(second))
                throw new DirectoryNotFoundException($"Folder \"{second}\" tidak ditemukan (flashdisk belum terpasang?).");
            File.Copy(local, Path.Combine(second, Path.GetFileName(local)), true);
            PruneDir(second, 30);
            SettingsService.Set("last_backup2", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        }
        catch (Exception ex)
        {
            LastWarning = "Backup ke media kedua GAGAL: " + ex.Message;
        }
        return local;
    }

    private static void PruneDir(string dir, int keep)
    {
        var old = Directory.GetFiles(dir, "kasir_atk_*.db")
                           .OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase).Skip(keep);
        foreach (var f in old) { try { File.Delete(f); } catch { } }
    }

    /// <summary>Teks pengingat bila backup ke media kedua belum diatur / sudah lama. Null bila aman.</summary>
    public static string? Reminder()
    {
        if (SecondDir.Length == 0)
            return "Folder backup kedua BELUM diatur (Pengaturan > Backup). Simpan salinan di flashdisk / Google Drive.";
        var last = SettingsService.Get("last_backup2");
        if (!DateTime.TryParse(last, out var t))
            return "Backup ke media kedua belum pernah berhasil.";
        var days = (DateTime.Now - t).TotalDays;
        return days > ReminderDays ? $"Backup ke media kedua terakhir {t:dd/MM/yyyy HH:mm} ({(int)days} hari lalu). Segera backup." : null;
    }

    /// <summary>
    /// Memulihkan database dari berkas backup. Berkas diperiksa dulu (integritas dan versi skema);
    /// kondisi sekarang dibackup lebih dulu. Setelah ini aplikasi HARUS dimulai ulang oleh pemanggil.
    /// </summary>
    public static void Restore(string file)
    {
        if (!File.Exists(file)) throw new FileNotFoundException("Berkas backup tidak ditemukan.");
        if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(Database.DbPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Itu adalah database yang sedang dipakai. Pilih berkas backup.");

        // Periksa salinan sementara, supaya berkas asli (mis. di flashdisk) tidak tersentuh.
        var temp = Path.Combine(Path.GetTempPath(), "kasir_restore_check_" + Guid.NewGuid().ToString("N") + ".db");
        File.Copy(file, temp, true);
        try
        {
            using (var conn = new SqliteConnection($"Data Source={temp};Pooling=False"))
            {
                conn.Open();
                string check;
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "PRAGMA integrity_check;";
                    check = Convert.ToString(cmd.ExecuteScalar()) ?? "";
                }
                if (check != "ok") throw new InvalidOperationException("Berkas backup rusak (integrity_check: " + check + ").");

                int version = Migrator.GetVersion(conn);
                if (version < 1) throw new InvalidOperationException("Ini bukan berkas backup Kasir ATK.");
                if (version > Migrator.LatestVersion)
                    throw new InvalidOperationException("Backup berasal dari versi aplikasi yang lebih baru. Perbarui aplikasi dulu.");
            }
        }
        catch (SqliteException ex)
        {
            throw new InvalidOperationException("Berkas bukan database yang valid: " + ex.Message);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { File.Delete(temp); } catch { }
        }

        Database.BackupNow("sebelum-restore");
        SqliteConnection.ClearAllPools();
        foreach (var ext in new[] { "-wal", "-shm" })
        {
            var f = Database.DbPath + ext;
            if (File.Exists(f)) File.Delete(f);
        }
        File.Copy(file, Database.DbPath, true);
    }
}
