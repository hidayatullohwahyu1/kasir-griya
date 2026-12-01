using Dapper;
using KasirATK.Data;

namespace KasirATK.Services;

public static class SettingsService
{
    public static string? Get(string key)
    {
        using var conn = Database.Open();
        return conn.ExecuteScalar<string?>("SELECT value FROM settings WHERE key = @key", new { key });
    }

    public static void Set(string key, string value)
    {
        using var conn = Database.Open();
        conn.Execute(
            "INSERT INTO settings (key, value) VALUES (@key, @value) " +
            "ON CONFLICT(key) DO UPDATE SET value = excluded.value",
            new { key, value });
    }

    public static TierMode GetTierMode() => PricingService.ParseMode(Get("tier_mode"));
}
