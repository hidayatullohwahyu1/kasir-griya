using Dapper;
using KasirATK.Data;
using KasirATK.Helpers;
using KasirATK.Models;

namespace KasirATK.Services;

public static class AuthService
{
    public static User? CurrentUser { get; private set; }

    public static bool HasAnyUser()
    {
        using var conn = Database.Open();
        return conn.ExecuteScalar<long>("SELECT COUNT(*) FROM users") > 0;
    }

    public static List<User> GetActiveUsers()
    {
        using var conn = Database.Open();
        return conn.Query<User>(
            "SELECT id, name, role, pin_hash, is_active FROM users WHERE is_active = 1 ORDER BY name").ToList();
    }

    /// <summary>Membuat pemilik pertama saat aplikasi baru dijalankan.</summary>
    public static void CreateFirstOwner(string name, string pin)
    {
        using var conn = Database.Open();
        conn.Execute(
            "INSERT INTO users (name, role, pin_hash, is_active) VALUES (@name, 'PEMILIK', @hash, 1)",
            new { name = name.Trim(), hash = PinHasher.Hash(pin) });
    }

    public static bool Login(long userId, string pin)
    {
        using var conn = Database.Open();
        var user = conn.QuerySingleOrDefault<User>(
            "SELECT id, name, role, pin_hash, is_active FROM users WHERE id = @userId AND is_active = 1",
            new { userId });

        if (user == null || !PinHasher.Verify(pin, user.PinHash)) return false;
        CurrentUser = user;
        return true;
    }

    public static void Logout() => CurrentUser = null;
}
