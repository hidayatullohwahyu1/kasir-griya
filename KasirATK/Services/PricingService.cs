using KasirATK.Models;

namespace KasirATK.Services;

public enum TierMode { All, Marginal }

public record PriceResult(long Total, long UnitPrice);

/// <summary>
/// Menghitung harga jasa bertingkat. Murni hitungan (tanpa database) supaya mudah diuji.
///
/// ALL      : seluruh jumlah memakai harga tingkat tertinggi yang tercapai.
///            Tarif 1-10=300, 11-100=250, 101+=200 -> 150 lembar = 150 x 200 = 30.000
/// MARGINAL : tiap bagian jumlah memakai tarif tingkatnya masing-masing.
///            150 lembar = 10x300 + 90x250 + 50x200 = 35.500
/// </summary>
public static class PricingService
{
    public static PriceResult Calculate(IEnumerable<PriceTier> tiers, long qty, TierMode mode)
    {
        if (qty <= 0) return new PriceResult(0, 0);

        var t = tiers.OrderBy(x => x.MinQty).ToList();
        if (t.Count == 0) throw new InvalidOperationException("Jasa ini belum punya tarif.");

        long total = 0;
        if (mode == TierMode.All)
        {
            var applicable = t.LastOrDefault(x => x.MinQty <= qty) ?? t[0];
            total = qty * applicable.Price;
        }
        else
        {
            for (int i = 0; i < t.Count; i++)
            {
                long from = i == 0 ? 1 : t[i].MinQty;
                if (from > qty) break;
                long to = i == t.Count - 1 ? qty : Math.Min(qty, t[i + 1].MinQty - 1);
                total += (to - from + 1) * t[i].Price;
            }
        }

        long unit = (long)Math.Round((decimal)total / qty, MidpointRounding.AwayFromZero);
        return new PriceResult(total, unit);
    }

    public static TierMode ParseMode(string? value) =>
        string.Equals(value, "MARGINAL", StringComparison.OrdinalIgnoreCase) ? TierMode.Marginal : TierMode.All;

    public static string ModeToString(TierMode mode) => mode == TierMode.Marginal ? "MARGINAL" : "ALL";

    /// <summary>Daftar tarif harus punya tingkat mulai 1, tanpa duplikat, harga tidak negatif.</summary>
    public static string? Validate(IReadOnlyCollection<PriceTier> tiers)
    {
        if (tiers.Count == 0) return "Isi minimal satu tarif.";
        if (!tiers.Any(x => x.MinQty == 1)) return "Harus ada tarif yang dimulai dari jumlah 1.";
        if (tiers.Any(x => x.MinQty < 1)) return "Jumlah mulai minimal 1.";
        if (tiers.Select(x => x.MinQty).Distinct().Count() != tiers.Count) return "Ada jumlah mulai yang kembar.";
        if (tiers.Any(x => x.Price < 0)) return "Harga tidak boleh negatif.";
        return null;
    }
}
