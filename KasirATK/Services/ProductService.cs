using Dapper;
using KasirATK.Data;
using KasirATK.Models;
using Microsoft.Data.Sqlite;

namespace KasirATK.Services;

public static class ProductService
{
    public static List<Product> Search(string? query, bool includeInactive = false)
    {
        using var conn = Database.Open();
        const string sql = @"
            SELECT p.id, p.sku, p.barcode, p.name, p.category_id, c.name AS category_name,
                   p.base_unit, p.sell_price, p.avg_cost, p.stock, p.min_stock, p.is_active
            FROM products p
            LEFT JOIN categories c ON c.id = p.category_id
            WHERE (@all = 1 OR p.is_active = 1)
              AND (@q = '' OR p.name LIKE @like OR p.sku LIKE @like OR IFNULL(p.barcode, '') LIKE @like)
            ORDER BY p.name";
        var q = (query ?? "").Trim();
        return conn.Query<Product>(sql, new { all = includeInactive ? 1 : 0, q, like = "%" + q + "%" }).ToList();
    }

    /// <summary>
    /// Jalur cepat pemindai barcode: cocok PERSIS dengan barcode atau SKU (huruf besar/kecil diabaikan, sama seperti
    /// sebelumnya), memakai indeks NOCASE. Mengembalikan maksimal 2 baris; lebih dari 1 berarti kode ganda.
    /// </summary>
    public static List<Product> FindExact(string code)
    {
        var q = (code ?? "").Trim();
        if (q.Length == 0) return new();
        using var conn = Database.Open();
        const string sql = @"
            SELECT p.id, p.sku, p.barcode, p.name, p.category_id, c.name AS category_name,
                   p.base_unit, p.sell_price, p.avg_cost, p.stock, p.min_stock, p.is_active
            FROM products p
            LEFT JOIN categories c ON c.id = p.category_id
            WHERE p.is_active = 1
              AND (p.barcode = @q COLLATE NOCASE OR p.sku = @q COLLATE NOCASE)
            LIMIT 2";
        return conn.Query<Product>(sql, new { q }).ToList();
    }

    public static List<Category> GetCategories()
    {
        using var conn = Database.Open();
        return conn.Query<Category>("SELECT id, name FROM categories ORDER BY name").ToList();
    }

    public static List<ProductUnit> GetUnits(long productId)
    {
        using var conn = Database.Open();
        return conn.Query<ProductUnit>(
            "SELECT id, product_id, unit_name, qty_in_base, sell_price FROM product_units " +
            "WHERE product_id = @productId ORDER BY qty_in_base", new { productId }).ToList();
    }

    public static string NextSku()
    {
        using var conn = Database.Open();
        var next = conn.ExecuteScalar<long>("SELECT IFNULL(MAX(id), 0) + 1 FROM products");
        return "BRG-" + next.ToString("D4");
    }

    /// <summary>
    /// Simpan barang baru/ubah. Untuk barang baru, initialStock (satuan terkecil) dicatat sebagai
    /// pergerakan stok ADJUSTMENT "Stok awal". Stok barang lama TIDAK diubah di sini
    /// (lewat pembelian atau penyesuaian di fase berikutnya).
    /// </summary>
    public static void Save(Product p, List<ProductUnit> units, long initialStock, long userId)
    {
        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            if (p.Id == 0)
            {
                p.Id = conn.ExecuteScalar<long>(@"
                    INSERT INTO products (sku, barcode, name, category_id, base_unit, sell_price, avg_cost, stock, min_stock, is_active)
                    VALUES (@Sku, @Barcode, @Name, @CategoryId, @BaseUnit, @SellPrice, @AvgCost, 0, @MinStock, @IsActive);
                    SELECT last_insert_rowid();", p, tx);

                if (initialStock > 0)
                {
                    var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    conn.Execute("UPDATE products SET stock = stock + @q WHERE id = @id",
                        new { q = initialStock, id = p.Id }, tx);
                    conn.Execute(@"
                        INSERT INTO stock_movements (product_id, moved_at, type, qty_change, ref_type, note, created_by)
                        VALUES (@id, @now, 'ADJUSTMENT', @q, 'manual', 'Stok awal', @userId)",
                        new { id = p.Id, now, q = initialStock, userId }, tx);
                }
            }
            else
            {
                conn.Execute(@"
                    UPDATE products SET sku = @Sku, barcode = @Barcode, name = @Name, category_id = @CategoryId,
                           base_unit = @BaseUnit, sell_price = @SellPrice, avg_cost = @AvgCost,
                           min_stock = @MinStock, is_active = @IsActive
                    WHERE id = @Id", p, tx);
            }

            conn.Execute("DELETE FROM product_units WHERE product_id = @id", new { id = p.Id }, tx);
            foreach (var u in units)
            {
                conn.Execute(@"
                    INSERT INTO product_units (product_id, unit_name, qty_in_base, sell_price)
                    VALUES (@pid, @UnitName, @QtyInBase, @SellPrice)",
                    new { pid = p.Id, u.UnitName, u.QtyInBase, u.SellPrice }, tx);
            }

            tx.Commit();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19) // constraint
        {
            tx.Rollback();
            throw new InvalidOperationException(
                "Kode barang (SKU) sudah dipakai barang lain, atau satuan ganda pada barang yang sama.");
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public static void SetActive(long productId, bool active)
    {
        using var conn = Database.Open();
        conn.Execute("UPDATE products SET is_active = @a WHERE id = @id",
            new { a = active ? 1 : 0, id = productId });
    }
}
