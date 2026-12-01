using Dapper;
using KasirATK.Data;
using KasirATK.Models;
using Microsoft.Data.Sqlite;

namespace KasirATK.Services;

/// <summary>Katalog jasa: jasa (Fotokopi, Print, ...) -> varian (A4 Hitam Putih, ...) -> tarif bertingkat.</summary>
public static class ServiceCatalog
{
    public static List<ServiceVariant> ListVariants(bool includeInactive = false)
    {
        using var conn = Database.Open();
        const string sql = @"
            SELECT v.id, v.service_id, s.name AS service_name, v.name, v.unit,
                   v.material_product_id, p.name AS material_product_name,
                   v.material_qty, v.unit_cost, v.is_quick, v.is_active
            FROM service_variants v
            JOIN services s ON s.id = v.service_id
            LEFT JOIN products p ON p.id = v.material_product_id
            WHERE (@all = 1 OR v.is_active = 1)
            ORDER BY s.name, v.name";
        return conn.Query<ServiceVariant>(sql, new { all = includeInactive ? 1 : 0 }).ToList();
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

    public static void SaveVariant(ServiceVariant v, string serviceName, List<PriceTier> tiers)
    {
        serviceName = serviceName.Trim();
        if (serviceName.Length == 0) throw new InvalidOperationException("Nama jasa wajib diisi.");
        if (string.IsNullOrWhiteSpace(v.Name)) throw new InvalidOperationException("Nama varian wajib diisi.");
        var err = PricingService.Validate(tiers);
        if (err != null) throw new InvalidOperationException(err);

        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            v.ServiceId = GetOrCreateService(conn, tx, serviceName);

            if (v.Id == 0)
            {
                v.Id = conn.ExecuteScalar<long>(@"
                    INSERT INTO service_variants
                      (service_id, name, unit, material_product_id, material_qty, unit_cost, is_quick, is_active)
                    VALUES (@ServiceId, @Name, @Unit, @MaterialProductId, @MaterialQty, @UnitCost, @IsQuick, @IsActive);
                    SELECT last_insert_rowid();", v, tx);
            }
            else
            {
                conn.Execute(@"
                    UPDATE service_variants SET service_id = @ServiceId, name = @Name, unit = @Unit,
                           material_product_id = @MaterialProductId, material_qty = @MaterialQty,
                           unit_cost = @UnitCost, is_quick = @IsQuick, is_active = @IsActive
                    WHERE id = @Id", v, tx);
            }

            conn.Execute("DELETE FROM service_price_tiers WHERE variant_id = @id", new { id = v.Id }, tx);
            foreach (var t in tiers)
                conn.Execute(
                    "INSERT INTO service_price_tiers (variant_id, min_qty, price) VALUES (@vid, @MinQty, @Price)",
                    new { vid = v.Id, t.MinQty, t.Price }, tx);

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

    public static void SetVariantActive(long variantId, bool active)
    {
        using var conn = Database.Open();
        conn.Execute("UPDATE service_variants SET is_active = @a WHERE id = @id",
            new { a = active ? 1 : 0, id = variantId });
    }

    /// <summary>Contoh jasa agar mudah menguji. Harga hanya contoh; ubah sesuai tarif Anda.</summary>
    public static int SeedSamples()
    {
        var samples = new (string Service, string Variant, string Unit, long[][] Tiers, bool Quick)[]
        {
            ("Fotokopi", "A4 Hitam Putih", "lembar", new[]{ new[]{1L,300L}, new[]{11L,250L}, new[]{101L,200L} }, true),
            ("Fotokopi", "F4 Hitam Putih", "lembar", new[]{ new[]{1L,350L}, new[]{11L,300L}, new[]{101L,250L} }, true),
            ("Print",    "A4 Hitam Putih", "lembar", new[]{ new[]{1L,1000L} }, true),
            ("Scan",     "Dokumen",        "lembar", new[]{ new[]{1L,2000L} }, true),
        };

        int added = 0;
        var existing = ListVariants(true).Select(x => (x.ServiceName + "|" + x.Name).ToLowerInvariant()).ToHashSet();
        foreach (var s in samples)
        {
            if (existing.Contains((s.Service + "|" + s.Variant).ToLowerInvariant())) continue;
            var v = new ServiceVariant { Name = s.Variant, Unit = s.Unit, IsQuick = s.Quick, IsActive = true };
            var tiers = s.Tiers.Select(t => new PriceTier { MinQty = t[0], Price = t[1] }).ToList();
            SaveVariant(v, s.Service, tiers);
            added++;
        }
        return added;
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
