using KasirATK.Models;

namespace KasirATK.Services;

public enum TierMode { All, Marginal }

public record PriceResult(long Total, long UnitPrice);

/// <summary>Hasil harga satu baris jasa. Detail = rincian singkat untuk nama baris (mis. "3 paket + 1 lbr").</summary>
public record LinePrice(long Total, long UnitPrice, string Detail);

/// <summary>
/// Menghitung harga jasa bertingkat. Murni hitungan (tanpa database) supaya mudah diuji.
///
/// ALL      : seluruh jumlah memakai harga tingkat tertinggi yang tercapai.
///            Tarif 1-10=300, 11-100=250, 101+=200 -> 150 lembar = 150 x 200 = 30.000
/// MARGINAL : tiap bagian jumlah memakai tarif tingkatnya masing-masing.
///            150 lembar = 10x300 + 90x250 + 50x200 = 35.500
///
/// Aturan tambahan (Aturan Harga Griya Copy), lihat PriceLine / PriceCart:
///   kelompok partai : tingkat dipilih dari total jumlah semua baris satu nota dengan kelompok sama (aturan ALL)
///   paket           : tiap N satuan = harga paket, hanya selama tingkat pertama (mis. 3 lembar = Rp1.000)
///   tebal           : harga per buku dipilih dari tebal dokumen (jilid)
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

        return new PriceResult(total, Average(total, qty));
    }

    /// <summary>
    /// Harga satu baris jasa.
    /// tierQty  : jumlah acuan untuk memilih tingkat (total kelompok partai), atau null bila tanpa kelompok.
    /// packQty  : isi paket (0 / 1 = tanpa paket), packPrice: harga per paket.
    /// </summary>
    public static LinePrice PriceLine(IEnumerable<PriceTier> tiers, long qty, long? tierQty, long packQty, long packPrice, TierMode mode)
    {
        if (qty <= 0) return new LinePrice(0, 0, "");
        var t = tiers.OrderBy(x => x.MinQty).ToList();
        if (t.Count == 0) throw new InvalidOperationException("Jasa ini belum punya tarif.");

        long total;
        bool firstTier;
        string detail = "";
        if (tierQty is long gq)
        {
            // Kelompok partai: satu harga untuk seluruh jumlah, dipilih dari total kelompok (aturan ALL).
            var tier = t.LastOrDefault(x => x.MinQty <= Math.Max(gq, qty)) ?? t[0];
            total = qty * tier.Price;
            firstTier = ReferenceEquals(tier, t[0]);
            if (!firstTier) detail = "harga partai";
        }
        else
        {
            total = Calculate(t, qty, mode).Total;
            firstTier = t.Count == 1 || qty < t[1].MinQty;
        }

        if (firstTier && packQty > 1 && packPrice > 0 && qty >= packQty)
        {
            long packs = qty / packQty, rest = qty % packQty;
            long packTotal = packs * packPrice + rest * t[0].Price;
            if (packTotal < total)
            {
                total = packTotal;
                detail = rest > 0 ? $"{packs} paket + {rest} lbr" : $"{packs} paket";
            }
        }
        return new LinePrice(total, Average(total, qty), detail);
    }

    /// <summary>Harga per buku menurut tebal dokumen: tarif dengan "mulai tebal" tertinggi yang tercapai.</summary>
    public static long PriceBySize(IEnumerable<PriceTier> tiers, long size)
    {
        var t = tiers.OrderBy(x => x.MinQty).ToList();
        if (t.Count == 0) throw new InvalidOperationException("Jasa ini belum punya tarif.");
        return (t.LastOrDefault(x => x.MinQty <= size) ?? t[0]).Price;
    }

    /// <summary>
    /// Hitung ulang harga SELURUH keranjang (kelompok partai bergantung pada baris lain).
    /// Mengembalikan indeks baris yang berubah (untuk menyegarkan tampilan).
    /// </summary>
    public static List<int> PriceCart(IList<CartLine> lines, TierMode mode)
    {
        var groupQty = lines
            .Where(l => l.IsTieredService && !string.IsNullOrWhiteSpace(l.PriceGroup))
            .GroupBy(l => GroupKey(l.PriceGroup))
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

        var changed = new List<int>();
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            var before = (l.UnitPrice, l.LineTotal, l.ItemName);
            PriceOne(l, mode, string.IsNullOrWhiteSpace(l.PriceGroup) ? null : groupQty.GetValueOrDefault(GroupKey(l.PriceGroup)));
            if (before != (l.UnitPrice, l.LineTotal, l.ItemName)) changed.Add(i);
        }
        return changed;
    }

    private static void PriceOne(CartLine l, TierMode mode, long? groupQty)
    {
        if (l.IsManual)
        {
            l.LineTotal = l.Quantity * l.UnitPrice;
            return;
        }
        if (l.OverridePrice.HasValue)
        {
            l.UnitPrice = l.OverridePrice.Value;
            l.LineTotal = l.Quantity * l.UnitPrice;
            if (l.BaseName.Length > 0) l.ItemName = l.Label(l.InputMode == InputModes.Thickness ? $"{l.BaseName} ({l.Size} lbr)" : l.BaseName);
            return;
        }
        if (l.Bon && l.BonPrice > 0 && l.ItemType == "SERVICE")
        {
            // Nota bon (masih ada sisa utang): harga bon rata, paket dan harga partai tidak berlaku.
            l.UnitPrice = l.BonPrice;
            l.LineTotal = l.Quantity * l.BonPrice;
            if (l.BaseName.Length > 0) l.ItemName = l.Label($"{l.BaseName} (harga bon)");
            return;
        }
        if (l.ItemType != "SERVICE" || l.Tiers.Count == 0)
        {
            l.LineTotal = l.Quantity * l.UnitPrice;
            return;
        }

        string detail;
        if (l.InputMode == InputModes.Thickness)
        {
            l.UnitPrice = PriceBySize(l.Tiers, l.Size);
            l.LineTotal = l.Quantity * l.UnitPrice;
            detail = $"{l.Size} lbr";
        }
        else
        {
            var r = PriceLine(l.Tiers, l.Quantity, groupQty, l.PackQty, l.PackPrice, mode);
            l.UnitPrice = r.UnitPrice;
            l.LineTotal = r.Total;    // total langsung, bukan UnitPrice x Quantity (hindari selisih pembulatan)
            detail = r.Detail;
        }
        if (l.BaseName.Length > 0) l.ItemName = l.Label(detail.Length > 0 ? $"{l.BaseName} ({detail})" : l.BaseName);
    }

    private static string GroupKey(string? g) => (g ?? "").Trim().ToUpperInvariant();

    private static long Average(long total, long qty) =>
        qty <= 0 ? 0 : (long)Math.Round((decimal)total / qty, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Pecah halaman x rangkap menjadi lembar. 1 sisi: lembar = halaman x rangkap.
    /// 2 sisi: tiap rangkap = (halaman div 2) lembar bolak-balik + (halaman mod 2) lembar 1 sisi.
    /// </summary>
    public static (long Duplex, long Single) SplitPages(long pages, long copies, bool duplex)
    {
        if (pages <= 0 || copies <= 0) return (0, 0);
        return duplex ? (pages / 2 * copies, pages % 2 * copies) : (0, pages * copies);
    }

    /// <summary>
    /// "Hitung dari uang": jumlah terbanyak n (1..upper) yang harganya cost(n) tidak melebihi uang.
    /// Dicari satu per satu karena harga tidak selalu naik (99 lembar bisa lebih mahal dari 100 lembar partai).
    /// Mengembalikan 0 bila uang tidak cukup untuk 1.
    /// </summary>
    public static long MaxCountWithin(long amount, long upper, Func<long, long> cost)
    {
        long best = 0;
        for (long n = 1; n <= upper; n++)
            if (cost(n) <= amount) best = n;
        return best;
    }

    /// <summary>Harga per satuan termurah yang mungkin (tarif atau paket), untuk membatasi pencarian MaxCountWithin.</summary>
    public static long CheapestUnitPrice(IEnumerable<PriceTier> tiers, long packQty, long packPrice)
    {
        long min = tiers.Select(t => t.Price).Where(p => p > 0).DefaultIfEmpty(1).Min();
        if (packQty > 1 && packPrice > 0) min = Math.Min(min, Math.Max(1, packPrice / packQty));
        return Math.Max(1, min);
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
