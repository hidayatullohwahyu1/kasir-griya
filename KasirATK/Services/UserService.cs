using Dapper;
using KasirATK.Data;
using KasirATK.Helpers;
using KasirATK.Models;

namespace KasirATK.Services;

/// <summary>Kelola pengguna (Pemilik dan Kasir). Hanya Pemilik yang boleh memanggil.</summary>
public static class UserService
{
    private static void RequireOwner()
    {
        if (AuthService.CurrentUser?.IsOwner != true) throw new InvalidOperationException("Hanya Pemilik yang boleh mengelola pengguna.");
    }

    public static bool IsValidPin(string pin) => pin.Length is >= 4 and <= 8 && pin.All(char.IsDigit);

    public static List<User> ListAll()
    {
        using var conn = Database.Open();
        return conn.Query<User>("SELECT id, name, role, pin_hash, is_active FROM users ORDER BY is_active DESC, role, name").ToList();
    }

    public static void Add(string name, string role, string pin)
    {
        RequireOwner();
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new InvalidOperationException("Nama wajib diisi.");
        if (role is not ("PEMILIK" or "KASIR")) throw new InvalidOperationException("Peran tidak dikenal.");
        if (!IsValidPin(pin)) throw new InvalidOperationException("PIN harus 4-8 angka.");

        using var conn = Database.Open();
        if (conn.ExecuteScalar<long>("SELECT COUNT(*) FROM users WHERE name = @name COLLATE NOCASE", new { name }) > 0)
            throw new InvalidOperationException("Nama pengguna sudah dipakai.");
        conn.Execute("INSERT INTO users (name, role, pin_hash, is_active) VALUES (@name, @role, @hash, 1)",
            new { name, role, hash = PinHasher.Hash(pin) });
    }

    public static void ResetPin(long userId, string pin)
    {
        RequireOwner();
        if (!IsValidPin(pin)) throw new InvalidOperationException("PIN harus 4-8 angka.");
        using var conn = Database.Open();
        conn.Execute("UPDATE users SET pin_hash = @hash WHERE id = @userId", new { hash = PinHasher.Hash(pin), userId });
    }

    public static void SetActive(long userId, bool active)
    {
        RequireOwner();
        using var conn = Database.Open();
        if (!active)
        {
            if (userId == AuthService.CurrentUser!.Id) throw new InvalidOperationException("Anda tidak bisa menonaktifkan akun yang sedang dipakai.");
            var role = conn.ExecuteScalar<string?>("SELECT role FROM users WHERE id = @userId", new { userId });
            if (role == "PEMILIK" &&
                conn.ExecuteScalar<long>("SELECT COUNT(*) FROM users WHERE role = 'PEMILIK' AND is_active = 1 AND id <> @userId", new { userId }) == 0)
                throw new InvalidOperationException("Harus ada minimal satu Pemilik aktif.");
        }
        conn.Execute("UPDATE users SET is_active = @a WHERE id = @userId", new { a = active ? 1 : 0, userId });
    }
}
