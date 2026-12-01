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

    /// <summary>Rapikan folder Backup (lihat <see cref="PruneDir"/>).</summary>
    public static void PruneBackups() => PruneDir(BackupDir);

    /// <summary>
    /// Retensi bertingkat agar kerusakan yang baru ketahuan belakangan masih bisa dipulihkan:
    /// simpan <paramref name="keepRecent"/> backup terbaru, PLUS backup sehat terakhir tiap minggu (8 minggu)
    /// dan tiap bulan (12 bulan). Backup berlabel "-RUSAK" tidak dipilih sebagai wakil minggu/bulan.
    /// </summary>
    public static void PruneDir(string dir, int keepRecent = 30)
    {
        if (!Directory.Exists(dir)) return;
        var files = Directory.GetFiles(dir, "kasir_atk_*.db")
            .Select(f => (File: f, Date: ParseBackupDate(f)))
            .Where(x => x.Date != null)
            .OrderByDescending(x => x.Date)
            .ToList();

        var keep = new HashSet<string>(files.Take(keepRecent).Select(x => x.File), StringComparer.OrdinalIgnoreCase);
        var healthy = files.Where(x => !x.File.Contains("-RUSAK", StringComparison.OrdinalIgnoreCase)).ToList();
        var now = DateTime.Now;
        foreach (var g in healthy.Where(x => x.Date > now.AddDays(-56))
                                 .GroupBy(x => System.Globalization.ISOWeek.GetYear(x.Date!.Value) * 100 + System.Globalization.ISOWeek.GetWeekOfYear(x.Date!.Value)))
            keep.Add(g.First().File);                                   // terbaru di minggu itu
        foreach (var g in healthy.Where(x => x.Date > now.AddMonths(-12)).GroupBy(x => x.Date!.Value.Year * 100 + x.Date!.Value.Month))
            keep.Add(g.First().File);                                   // terbaru di bulan itu

        foreach (var x in files.Where(x => !keep.Contains(x.File)))
        {
            try { File.Delete(x.File); } catch { /* abaikan, coba lagi lain waktu */ }
        }
    }

    /// <summary>Tanggal dari nama berkas kasir_atk_yyyyMMdd_HHmmss_label.db (null bila tidak cocok: tidak disentuh).</summary>
    private static DateTime? ParseBackupDate(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        return name.Length >= 25 && DateTime.TryParseExact(name.Substring(10, 15), "yyyyMMdd_HHmmss",
                   System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
            ? d : null;
    }
}
