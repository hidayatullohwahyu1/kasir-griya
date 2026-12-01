using Microsoft.Data.Sqlite;

namespace KasirATK.Data;

/// <summary>
/// Migrasi skema berbasis PRAGMA user_version.
/// Versi 1 = Schema.sql (Embedded Resource). Versi berikutnya ditulis langsung sebagai teks SQL
/// di bawah ini, sehingga TIDAK perlu mengubah pengaturan proyek.
/// </summary>
public static class Migrator
{
    /// <summary>Versi 2 (Fase 7): simpan uang diterima &amp; kembalian untuk cetak ulang nota, pengaturan baru.</summary>
    public const string Migration2 = @"
ALTER TABLE sales ADD COLUMN cash_received INTEGER;
ALTER TABLE sales ADD COLUMN change_given INTEGER;
INSERT OR IGNORE INTO settings (key, value) VALUES
  ('receipt_footer', 'Terima kasih'),
  ('printer_name',   ''),
  ('backup_dir2',    ''),
  ('last_backup2',   '');
";

    // Resource = nama berkas Embedded Resource, atau null bila SQL ada di kolom Sql.
    private static readonly (int Version, string? Resource, string? Sql)[] Migrations =
    {
        (1, "Schema.sql", null),
        (2, null, Migration2),
    };

    public static int LatestVersion => Migrations.Max(m => m.Version);

    /// <summary>Menjalankan semua migrasi yang belum diterapkan. Mengembalikan versi skema akhir.</summary>
    public static int Run()
    {
        using var conn = Database.Open();

        int current = GetVersion(conn);
        int target = LatestVersion;
        if (current >= target) return current;

        // Database lama (sudah berisi data) dibackup dulu sebelum struktur diubah.
        if (current > 0)
            Database.BackupNow($"sebelum-migrasi-v{current}-ke-v{target}");

        foreach (var m in Migrations.Where(m => m.Version > current).OrderBy(m => m.Version))
        {
            var sql = m.Sql ?? ReadResource(m.Resource!);

            using var tx = conn.BeginTransaction();
            try
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = sql;
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = $"PRAGMA user_version = {m.Version};";
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
        return GetVersion(conn);
    }

    public static int GetVersion(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static string ReadResource(string fileName)
    {
        var asm = typeof(Migrator).Assembly;
        var name = asm.GetManifestResourceNames()
                      .FirstOrDefault(n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase))
                   ?? throw new InvalidOperationException(
                       $"Berkas '{fileName}' tidak ditemukan. Pastikan Build Action = Embedded resource.");

        using var stream = asm.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
