using Microsoft.Data.Sqlite;

namespace KasirATK.Data;

/// <summary>Koneksi SQLite, lokasi file, dan backup.</summary>
public static class Database
{
    /// <summary>
    /// Folder data. Bawaan: %LOCALAPPDATA%\KasirATK. Variabel lingkungan KASIR_DATA_DIR bisa menunjuk folder lain
    /// (mis. untuk uji coba tanpa menyentuh data toko yang asli).
    /// </summary>
    public static string DataDir { get; } =
        Environment.GetEnvironmentVariable("KASIR_DATA_DIR") is { Length: > 0 } dir
            ? Path.GetFullPath(dir)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KasirATK");

    public static string DbPath => Path.Combine(DataDir, "kasir_atk.db");
    public static string BackupDir => Path.Combine(DataDir, "Backup");

    public static void EnsureFolders()
    {
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(BackupDir);
    }

    /// <summary>
    /// Membuka koneksi baru. Selalu pakai "using". PRAGMA diterapkan di setiap koneksi
    /// karena foreign_keys dan synchronous berlaku per koneksi.
    /// </summary>
    public static SqliteConnection Open()
    {
        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = DbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        }.ToString();

        var conn = new SqliteConnection(cs);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            "PRAGMA journal_mode = WAL;" +      // aman terhadap mati lampu, tulis lebih cepat
            "PRAGMA synchronous = FULL;" +      // data benar-benar ditulis ke disk saat commit
            "PRAGMA busy_timeout = 5000;";
        cmd.ExecuteNonQuery();
        return conn;
    }

    /// <summary>Backup memakai API backup SQLite (aman walau database sedang terbuka).</summary>
    public static string BackupNow(string label)
    {
        EnsureFolders();
        var safe = string.Concat(label.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'));
        var file = Path.Combine(BackupDir, $"kasir_atk_{DateTime.Now:yyyyMMdd_HHmmss}_{safe}.db");

        using var src = Open();
        using var dst = new SqliteConnection($"Data Source={file};Pooling=False");
        dst.Open();
        src.BackupDatabase(dst);
        return file;
    }

    /// <summary>Simpan hanya N backup terbaru di folder Backup.</summary>
    public static void PruneBackups(int keep = 30)
    {
        if (!Directory.Exists(BackupDir)) return;
        var old = Directory.GetFiles(BackupDir, "kasir_atk_*.db")
                           .OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase)
                           .Skip(keep);
        foreach (var f in old)
        {
            try { File.Delete(f); } catch { /* abaikan, coba lagi lain waktu */ }
        }
    }
}
