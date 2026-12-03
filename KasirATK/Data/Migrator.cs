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

    /// <summary>
    /// Versi 3: indeks untuk filter yang sering dipakai (dashboard, kas, laporan, pesanan, pelanggan)
    /// dan pencarian barcode/SKU persis tanpa membedakan huruf besar-kecil. Hanya menambah indeks, data tidak berubah.
    /// </summary>
    public const string Migration3 = @"
CREATE INDEX IF NOT EXISTS ix_payments_paid_at  ON payments(paid_at);
CREATE INDEX IF NOT EXISTS ix_payments_order    ON payments(order_id);
CREATE INDEX IF NOT EXISTS ix_expenses_date     ON expenses(expense_date);
CREATE INDEX IF NOT EXISTS ix_sales_customer    ON sales(customer_id);
CREATE INDEX IF NOT EXISTS ix_products_barcode  ON products(barcode COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS ix_products_sku_nc   ON products(sku COLLATE NOCASE);
";

    /// <summary>
    /// Versi 4: indeks sebagian untuk nota yang belum lunas (dashboard & menu Piutang tidak perlu memindai
    /// seluruh nota bertahun-tahun). Hanya menambah indeks, data tidak berubah.
    /// </summary>
    public const string Migration4 = @"
CREATE INDEX IF NOT EXISTS ix_sales_open ON sales(sale_date)
  WHERE status = 'SELESAI' AND payment_status <> 'LUNAS';
";

    /// <summary>
    /// Versi 5: aturan harga jasa (Aturan Harga Griya Copy). Hanya menambah kolom; varian lama tetap berperilaku sama
    /// (input_mode QTY, tanpa kelompok, tanpa paket).
    ///   input_mode     QTY = jumlah langsung | PAGES = halaman x rangkap | THICKNESS = tebal dokumen + jumlah buku
    ///   price_group    tingkat tarif dipilih dari total jumlah semua baris satu nota dengan kelompok yang sama
    ///   pack_qty/price paket (mis. 3 lembar = Rp1.000), hanya selama tingkat tarif pertama
    ///   odd_variant_id 2 sisi: halaman ganjil terakhir dihitung sebagai varian ini (1 sisi)
    ///   max_size       THICKNESS: tebal maksimal (lembar)
    /// </summary>
    public const string Migration5 = @"
ALTER TABLE service_variants ADD COLUMN input_mode TEXT NOT NULL DEFAULT 'QTY';
ALTER TABLE service_variants ADD COLUMN price_group TEXT;
ALTER TABLE service_variants ADD COLUMN pack_qty INTEGER NOT NULL DEFAULT 0;
ALTER TABLE service_variants ADD COLUMN pack_price INTEGER NOT NULL DEFAULT 0;
ALTER TABLE service_variants ADD COLUMN odd_variant_id INTEGER REFERENCES service_variants(id);
ALTER TABLE service_variants ADD COLUMN max_size INTEGER NOT NULL DEFAULT 0;
ALTER TABLE service_variants ADD COLUMN sort_order INTEGER NOT NULL DEFAULT 0;
";

    /// <summary>
    /// v6: harga bon (nota yang masih ada sisa utang). 0 = tetap harga biasa.
    /// Aturan Griya Copy: fotokopi 1 sisi Rp400, 2 sisi Rp800 per lembar, tanpa paket dan tanpa harga partai.
    /// </summary>
    public const string Migration6 = @"
ALTER TABLE service_variants ADD COLUMN bon_price INTEGER NOT NULL DEFAULT 0;
UPDATE service_variants SET bon_price = 400
 WHERE LOWER(TRIM(name)) = '1 sisi' AND service_id IN (SELECT id FROM services WHERE LOWER(TRIM(name)) = 'fotokopi');
UPDATE service_variants SET bon_price = 800
 WHERE LOWER(TRIM(name)) = '2 sisi' AND service_id IN (SELECT id FROM services WHERE LOWER(TRIM(name)) = 'fotokopi');
";

    // Resource = nama berkas Embedded Resource, atau null bila SQL ada di kolom Sql.
    private static readonly (int Version, string? Resource, string? Sql)[] Migrations =
    {
        (1, "Schema.sql", null),
        (2, null, Migration2),
        (3, null, Migration3),
        (4, null, Migration4),
        (5, null, Migration5),
        (6, null, Migration6),
    };

    public static int LatestVersion => Migrations.Max(m => m.Version);

    /// <summary>Menjalankan semua migrasi yang belum diterapkan. Mengembalikan versi skema akhir.</summary>
    public static int Run()
    {
        using var conn = Database.Open();

        // WAL (tahan mati lampu) dipastikan aktif SEBELUM cek versi: database hasil restore bisa saja belum WAL.
        // Tidak boleh di dalam transaksi.
        using (var wal = conn.CreateCommand())
        {
            wal.CommandText = "PRAGMA journal_mode = WAL;";
            var mode = Convert.ToString(wal.ExecuteScalar());
            if (!string.Equals(mode, "wal", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Mode WAL database tidak bisa diaktifkan (mode: " + mode + ").");
        }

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
