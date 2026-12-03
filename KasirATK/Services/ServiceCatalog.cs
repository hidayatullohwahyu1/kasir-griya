using Dapper;
using KasirATK.Data;
using KasirATK.Models;
using Microsoft.Data.Sqlite;

namespace KasirATK.Services;

/// <summary>Katalog jasa: jasa (Fotokopi, Print, ...) -> varian (1 sisi, ...) -> tarif bertingkat + aturan harga.</summary>
public static class ServiceCatalog
{
    private const string VariantSelect = @"
            SELECT v.id, v.service_id, s.name AS service_name, v.name, v.unit,
                   v.material_product_id, p.name AS material_product_name,
                   v.material_qty, v.unit_cost, v.is_quick, v.is_active,
                   v.input_mode, v.price_group, v.pack_qty, v.pack_price, v.odd_variant_id,
                   TRIM(os.name || ' ' || ov.name) AS odd_variant_name, v.max_size, v.sort_order, v.bon_price
            FROM service_variants v
            JOIN services s ON s.id = v.service_id
            LEFT JOIN products p ON p.id = v.material_product_id
            LEFT JOIN service_variants ov ON ov.id = v.odd_variant_id
            LEFT JOIN services os ON os.id = ov.service_id";

    public static List<ServiceVariant> ListVariants(bool includeInactive = false)
    {
        using var conn = Database.Open();
        return conn.Query<ServiceVariant>(VariantSelect + @"
            WHERE (@all = 1 OR v.is_active = 1)
            ORDER BY v.sort_order, s.name, v.name", new { all = includeInactive ? 1 : 0 }).ToList();
    }

    public static ServiceVariant? GetVariant(long id)
    {
        using var conn = Database.Open();
        return conn.QuerySingleOrDefault<ServiceVariant>(VariantSelect + " WHERE v.id = @id", new { id });
    }

    public static List<string> ListServiceNames()
    {
        using var conn = Database.Open();
        return conn.Query<string>("SELECT name FROM services ORDER BY name").ToList();
    }

    public static List<PriceTier> GetTiers(long variantId)
    {
        using var conn = Database.Open();
        return conn.Query<PriceTier>(
            "SELECT id, variant_id, min_qty, price FROM service_price_tiers WHERE variant_id = @variantId ORDER BY min_qty",
            new { variantId }).ToList();
    }

    /// <summary>Periksa aturan harga varian. Mengembalikan pesan kesalahan atau null.</summary>
    public static string? ValidateRules(ServiceVariant v)
    {
        if (v.InputMode is not (InputModes.Qty or InputModes.Pages or InputModes.Thickness)) return "Cara isi jumlah tidak dikenal.";
        if (v.PackQty < 0 || v.PackPrice < 0) return "Isi dan harga paket tidak boleh negatif.";
        if (v.PackQty == 1) return "Paket minimal berisi 2 (isi 0 bila tanpa paket).";
        if (v.PackQty > 1 && v.PackPrice <= 0) return "Isi harga paket.";
        if (v.PackQty > 1 && v.InputMode == InputModes.Thickness) return "Paket tidak bisa dipakai untuk jasa menurut tebal.";
        if (v.OddVariantId != null && v.InputMode != InputModes.Pages) return "Varian halaman ganjil hanya untuk cara isi \"halaman × rangkap\".";
        if (v.OddVariantId != null && v.OddVariantId == v.Id) return "Varian halaman ganjil tidak boleh varian ini sendiri.";
        if (v.MaxSize < 0) return "Tebal maksimal tidak boleh negatif.";
        if (v.BonPrice < 0) return "Harga bon tidak boleh negatif (isi 0 bila sama dengan harga biasa).";
        return null;
    }

    public static void SaveVariant(ServiceVariant v, string serviceName, List<PriceTier> tiers)
    {
        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            SaveVariantCore(conn, tx, v, serviceName, tiers);
            tx.Commit();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            tx.Rollback();
            throw new InvalidOperationException("Data tidak valid atau kembar (periksa tarif dan nama).");
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static void SaveVariantCore(SqliteConnection conn, SqliteTransaction tx, ServiceVariant v, string serviceName, List<PriceTier> tiers)
    {
        serviceName = serviceName.Trim();
        if (serviceName.Length == 0) throw new InvalidOperationException("Nama jasa wajib diisi.");
        if (string.IsNullOrWhiteSpace(v.Name)) throw new InvalidOperationException("Nama varian wajib diisi.");
        var err = PricingService.Validate(tiers) ?? ValidateRules(v);
        if (err != null) throw new InvalidOperationException(err);
        v.PriceGroup = string.IsNullOrWhiteSpace(v.PriceGroup) ? null : v.PriceGroup.Trim().ToUpperInvariant();
        if (v.PackQty <= 1) { v.PackQty = 0; v.PackPrice = 0; }
        if (v.InputMode != InputModes.Thickness) v.MaxSize = 0;

        v.ServiceId = GetOrCreateService(conn, tx, serviceName);

        if (v.Id == 0)
        {
            v.Id = conn.ExecuteScalar<long>(@"
                INSERT INTO service_variants
                  (service_id, name, unit, material_product_id, material_qty, unit_cost, is_quick, is_active,
                   input_mode, price_group, pack_qty, pack_price, odd_variant_id, max_size, sort_order, bon_price)
                VALUES (@ServiceId, @Name, @Unit, @MaterialProductId, @MaterialQty, @UnitCost, @IsQuick, @IsActive,
                        @InputMode, @PriceGroup, @PackQty, @PackPrice, @OddVariantId, @MaxSize, @SortOrder, @BonPrice);
                SELECT last_insert_rowid();", v, tx);
        }
        else
        {
            conn.Execute(@"
                UPDATE service_variants SET service_id = @ServiceId, name = @Name, unit = @Unit,
                       material_product_id = @MaterialProductId, material_qty = @MaterialQty,
                       unit_cost = @UnitCost, is_quick = @IsQuick, is_active = @IsActive,
                       input_mode = @InputMode, price_group = @PriceGroup, pack_qty = @PackQty, pack_price = @PackPrice,
                       odd_variant_id = @OddVariantId, max_size = @MaxSize, sort_order = @SortOrder, bon_price = @BonPrice
                WHERE id = @Id", v, tx);
        }

        conn.Execute("DELETE FROM service_price_tiers WHERE variant_id = @id", new { id = v.Id }, tx);
        foreach (var t in tiers)
            conn.Execute(
                "INSERT INTO service_price_tiers (variant_id, min_qty, price) VALUES (@vid, @MinQty, @Price)",
                new { vid = v.Id, t.MinQty, t.Price }, tx);
    }

    public static void SetVariantActive(long variantId, bool active)
    {
        using var conn = Database.Open();
        conn.Execute("UPDATE service_variants SET is_active = @a WHERE id = @id",
            new { a = active ? 1 : 0, id = variantId });
    }

    // ------------------------------------------------------------------ tarif Griya Copy

    private sealed record GriyaItem(int Sort, string Service, string Variant, string Unit, string Mode, long[][] Tiers,
        long Cost, string? Group = null, long PackQty = 0, long PackPrice = 0, string? OddOf = null, long MaxSize = 0, long Bon = 0);

    /// <summary>
    /// Daftar harga "Aturan Harga Griya Copy" (berlaku 2 Desember 2026). Tarif: { mulai jumlah / mulai tebal, harga }.
    /// Biaya per unit = perkiraan modal bagian 6. Yang tidak tercantum di sana (print hitam putih 2 sisi, laminating 4R)
    /// adalah perkiraan; ubah di Atur Harga bila perlu.
    /// </summary>
    private static readonly GriyaItem[] Griya =
    {
        new(10, "Fotokopi", "1 sisi", "lembar", InputModes.Pages, new[] { new[] { 1L, 350L }, new[] { 100L, 300L } }, 225, "FOTOKOPI", 3, 1000, Bon: 400),
        new(20, "Fotokopi", "2 sisi", "lembar", InputModes.Pages, new[] { new[] { 1L, 600L }, new[] { 100L, 550L } }, 330, "FOTOKOPI", OddOf: "Fotokopi|1 sisi", Bon: 800),
        new(30, "Print", "Hitam putih 1 sisi", "lembar", InputModes.Pages, new[] { new[] { 1L, 500L } }, 200),
        new(40, "Print", "Hitam putih 2 sisi", "lembar", InputModes.Pages, new[] { new[] { 1L, 900L } }, 300, OddOf: "Print|Hitam putih 1 sisi"),
        new(50, "Print", "Warna sedikit", "lembar", InputModes.Pages, new[] { new[] { 1L, 1000L } }, 350),
        new(60, "Print", "Warna sedang", "lembar", InputModes.Pages, new[] { new[] { 1L, 1500L } }, 550),
        new(70, "Print", "Warna penuh", "lembar", InputModes.Pages, new[] { new[] { 1L, 2500L } }, 1000),
        new(80, "Jilid", "Lakban", "buku", InputModes.Thickness, new[] { new[] { 1L, 4000L }, new[] { 51L, 6000L } }, 1900, MaxSize: 150),
        new(90, "Jilid", "Spiral", "buku", InputModes.Thickness, new[] { new[] { 1L, 8000L }, new[] { 51L, 10000L } }, 3500, MaxSize: 100),
        new(100, "Laminating", "Kartu (KTP/KIA)", "lembar", InputModes.Qty, new[] { new[] { 1L, 2000L } }, 250),
        new(110, "Laminating", "Foto 4R / 1/2 A4", "lembar", InputModes.Qty, new[] { new[] { 1L, 3000L } }, 500),
        new(120, "Laminating", "A4", "lembar", InputModes.Qty, new[] { new[] { 1L, 5000L } }, 900),
        new(130, "Laminating", "F4", "lembar", InputModes.Qty, new[] { new[] { 1L, 6000L } }, 1100),
    };

    private static string Key(string service, string variant) => (service + "|" + variant).ToLowerInvariant();

    /// <summary>Varian aktif yang BUKAN bagian tarif Griya Copy (akan dinonaktifkan saat memasang tarif).</summary>
    public static List<ServiceVariant> ListNonGriyaActive()
    {
        var keys = Griya.Select(g => Key(g.Service, g.Variant)).ToHashSet();
        return ListVariants(false).Where(v => !keys.Contains(Key(v.ServiceName, v.Name))).ToList();
    }

    /// <summary>
    /// Pasang tarif Griya Copy dalam SATU transaksi: varian dibuat atau diperbarui (bahan yang sudah ditautkan tetap),
    /// varian aktif lain dinonaktifkan (tidak dihapus; nota lama aman), dan aturan tarif diset ALL.
    /// Mengembalikan (jumlah varian dipasang, jumlah varian lain dinonaktifkan).
    /// </summary>
    public static (int Installed, int Deactivated) InstallGriyaTariff()
    {
        var existing = ListVariants(true).GroupBy(v => Key(v.ServiceName, v.Name)).ToDictionary(g => g.Key, g => g.First());
        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            var ids = new Dictionary<string, long>();
            foreach (var g in Griya.OrderBy(g => g.OddOf == null ? 0 : 1))     // varian 1 sisi dulu, baru 2 sisi
            {
                var key = Key(g.Service, g.Variant);
                existing.TryGetValue(key, out var old);
                var v = new ServiceVariant
                {
                    Id = old?.Id ?? 0, Name = g.Variant, Unit = g.Unit, UnitCost = g.Cost, IsQuick = true, IsActive = true,
                    MaterialProductId = old?.MaterialProductId, MaterialQty = old?.MaterialQty ?? 0,
                    InputMode = g.Mode, PriceGroup = g.Group, PackQty = g.PackQty, PackPrice = g.PackPrice,
                    MaxSize = g.MaxSize, SortOrder = g.Sort, BonPrice = g.Bon,
                    OddVariantId = g.OddOf == null ? null : ids[g.OddOf.ToLowerInvariant()]
                };
                var tiers = g.Tiers.Select(t => new PriceTier { MinQty = t[0], Price = t[1] }).ToList();
                SaveVariantCore(conn, tx, v, g.Service, tiers);
                ids[key] = v.Id;
            }

            var keep = ids.Values.ToList();
            int off = conn.Execute("UPDATE service_variants SET is_active = 0 WHERE is_active = 1 AND id NOT IN @keep", new { keep }, tx);
            conn.Execute("INSERT INTO settings (key, value) VALUES ('tier_mode', 'ALL') ON CONFLICT(key) DO UPDATE SET value = 'ALL'", transaction: tx);
            tx.Commit();
            return (ids.Count, off);
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    private static long GetOrCreateService(SqliteConnection conn, SqliteTransaction tx, string name)
    {
        var id = conn.ExecuteScalar<long?>(
            "SELECT id FROM services WHERE name = @name COLLATE NOCASE", new { name }, tx);
        if (id.HasValue) return id.Value;

        return conn.ExecuteScalar<long>(@"
            INSERT INTO services (code, name, is_active)
            VALUES ('JS-' || printf('%03d', (SELECT IFNULL(MAX(id), 0) + 1 FROM services)), @name, 1);
            SELECT last_insert_rowid();", new { name }, tx);
    }
}
