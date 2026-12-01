using Dapper;
using KasirATK.Data;
using KasirATK.Models;
using Microsoft.Data.Sqlite;

namespace KasirATK.Services;

public static class CustomerService
{
    public static List<CustomerRow> Search(string? query, bool includeInactive = false)
    {
        using var conn = Database.Open();
        var q = (query ?? "").Trim();
        return conn.Query<CustomerRow>(@"
            SELECT c.id, c.name, c.phone, c.address, c.is_active,
                   IFNULL((SELECT SUM(s.total - IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.sale_id = s.id), 0))
                           FROM sales s
                           WHERE s.customer_id = c.id AND s.status = 'SELESAI' AND s.payment_status <> 'LUNAS'), 0) AS debt
            FROM customers c
            WHERE (@all = 1 OR c.is_active = 1)
              AND (@q = '' OR c.name LIKE @like OR IFNULL(c.phone, '') LIKE @like)
            ORDER BY c.name",
            new { all = includeInactive ? 1 : 0, q, like = "%" + q + "%" }).ToList();
    }

    public static List<Customer> ListActive()
    {
        using var conn = Database.Open();
        return conn.Query<Customer>("SELECT id, name, phone, address, is_active FROM customers WHERE is_active = 1 ORDER BY name").ToList();
    }

    public static long Save(Customer c)
    {
        if (string.IsNullOrWhiteSpace(c.Name)) throw new InvalidOperationException("Nama pelanggan wajib diisi.");
        var name = c.Name.Trim();
        var phone = string.IsNullOrWhiteSpace(c.Phone) ? null : c.Phone.Trim();
        var address = string.IsNullOrWhiteSpace(c.Address) ? null : c.Address.Trim();

        using var conn = Database.Open();
        var dup = conn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM customers WHERE name = @name COLLATE NOCASE AND id <> @id", new { name, id = c.Id });
        if (dup > 0) throw new InvalidOperationException("Sudah ada pelanggan dengan nama itu. Tambahkan pembeda (mis. nama + instansi).");

        if (c.Id == 0)
            return conn.ExecuteScalar<long>(
                "INSERT INTO customers (name, phone, address, is_active) VALUES (@name, @phone, @address, 1); SELECT last_insert_rowid();",
                new { name, phone, address });

        conn.Execute("UPDATE customers SET name = @name, phone = @phone, address = @address, is_active = @a WHERE id = @id",
            new { name, phone, address, a = c.IsActive ? 1 : 0, id = c.Id });
        return c.Id;
    }

    public static void SetActive(long id, bool active)
    {
        using var conn = Database.Open();
        conn.Execute("UPDATE customers SET is_active = @a WHERE id = @id", new { a = active ? 1 : 0, id });
    }

    /// <summary>Cari pelanggan berdasarkan nama (tanpa beda huruf besar/kecil); buat baru bila belum ada.</summary>
    public static long GetOrCreate(SqliteConnection conn, SqliteTransaction tx, string name, string? phone)
    {
        name = name.Trim();
        phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

        var id = conn.ExecuteScalar<long?>("SELECT id FROM customers WHERE name = @name COLLATE NOCASE", new { name }, tx);
        if (id.HasValue)
        {
            if (phone != null)
                conn.Execute("UPDATE customers SET phone = @phone WHERE id = @id AND IFNULL(phone, '') = ''", new { phone, id = id.Value }, tx);
            return id.Value;
        }
        return conn.ExecuteScalar<long>(
            "INSERT INTO customers (name, phone, is_active) VALUES (@name, @phone, 1); SELECT last_insert_rowid();",
            new { name, phone }, tx);
    }
}
