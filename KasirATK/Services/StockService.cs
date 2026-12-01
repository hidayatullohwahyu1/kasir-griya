using Dapper;
using KasirATK.Data;
using KasirATK.Models;

namespace KasirATK.Services;

public static class StockService
{
    public static List<OpnameRow> LoadOpnameRows()
    {
        using var conn = Database.Open();
        return conn.Query<OpnameRow>(@"
            SELECT id AS product_id, sku, name, base_unit, stock AS system_stock
            FROM products WHERE is_active = 1 ORDER BY name").ToList();
    }

    /// <summary>
    /// Stok opname: stok barang DISETEL menjadi hasil hitung fisik. Selisih terhadap stok saat disimpan
    /// dicatat sebagai pergerakan OPNAME. Barang yang kolom hitungnya kosong tidak diubah.
    /// Sebaiknya dilakukan saat toko tutup agar tidak bercampur dengan penjualan.
    /// Mengembalikan jumlah barang yang stoknya berubah.
    /// </summary>
    public static int SaveOpname(IEnumerable<OpnameRow> rows, string note, long userId)
    {
        var counted = rows.Where(r => r.Counted.HasValue).ToList();
        if (counted.Any(r => r.Counted < 0)) throw new InvalidOperationException("Hasil hitung tidak boleh negatif.");

        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            var when = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            int changed = 0;
            foreach (var r in counted)
            {
                var current = conn.ExecuteScalar<long>("SELECT stock FROM products WHERE id = @id", new { id = r.ProductId }, tx);
                var delta = r.Counted!.Value - current;
                if (delta == 0) continue;

                conn.Execute("UPDATE products SET stock = @s WHERE id = @id", new { s = r.Counted.Value, id = r.ProductId }, tx);
                conn.Execute(@"
                    INSERT INTO stock_movements (product_id, moved_at, type, qty_change, ref_type, note, created_by)
                    VALUES (@id, @when, 'OPNAME', @delta, 'opname', @note, @userId)",
                    new { id = r.ProductId, when, delta, note, userId }, tx);
                changed++;
            }
            tx.Commit();
            return changed;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    /// <summary>Kartu stok: pergerakan terbaru lebih dulu, lengkap dengan saldo setelah tiap pergerakan.</summary>
    public static List<MoveRow> GetCard(long productId, int limit = 500)
    {
        using var conn = Database.Open();
        var current = conn.ExecuteScalar<long>("SELECT stock FROM products WHERE id = @productId", new { productId });
        var rows = conn.Query<MoveRow>(@"
            SELECT m.id, m.moved_at, m.type, m.qty_change, m.note, u.name AS user_name
            FROM stock_movements m LEFT JOIN users u ON u.id = m.created_by
            WHERE m.product_id = @productId
            ORDER BY m.moved_at DESC, m.id DESC LIMIT @limit", new { productId, limit }).ToList();

        long saldo = current;
        foreach (var r in rows)
        {
            r.Saldo = saldo;          // saldo SETELAH pergerakan ini
            saldo -= r.QtyChange;
        }
        return rows;
    }
}
