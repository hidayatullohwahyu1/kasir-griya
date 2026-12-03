namespace KasirATK.Models;

/// <summary>Cara kasir mengisi jumlah jasa.</summary>
public static class InputModes
{
    public const string Qty = "QTY";              // jumlah langsung
    public const string Pages = "PAGES";          // halaman x rangkap (lembar dihitung otomatis)
    public const string Thickness = "THICKNESS";  // tebal dokumen (lembar) menentukan harga, jumlah = buku
}

public class ServiceVariant
{
    public long Id { get; set; }
    public long ServiceId { get; set; }
    public string ServiceName { get; set; } = "";       // untuk tampilan
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "lembar";
    public long? MaterialProductId { get; set; }
    public string? MaterialProductName { get; set; }    // untuk tampilan
    public long MaterialQty { get; set; }               // pemakaian bahan per unit (satuan terkecil bahan)
    public long UnitCost { get; set; }                  // estimasi biaya per unit
    public bool IsQuick { get; set; }
    public bool IsActive { get; set; } = true;

    // Aturan harga (migrasi v5)
    public string InputMode { get; set; } = InputModes.Qty;
    public string? PriceGroup { get; set; }             // kelompok harga partai (mis. FOTOKOPI)
    public long PackQty { get; set; }                   // paket: isi (0 = tanpa paket)
    public long PackPrice { get; set; }                 // paket: harga per paket
    public long? OddVariantId { get; set; }             // 2 sisi: halaman ganjil terakhir dihitung varian ini
    public string? OddVariantName { get; set; }         // untuk tampilan
    public long MaxSize { get; set; }                   // THICKNESS: tebal maksimal (0 = tanpa batas)
    public long SortOrder { get; set; }
    public long BonPrice { get; set; }                  // harga bila nota masih ada sisa utang (0 = harga biasa) (v6)

    public string FullName => $"{ServiceName} {Name}".Trim();
    public bool IsDuplex => InputMode == InputModes.Pages && OddVariantId != null;

    /// <summary>Ringkasan aturan untuk tabel Atur Harga.</summary>
    public string RuleText
    {
        get
        {
            var parts = new List<string>();
            if (InputMode == InputModes.Pages) parts.Add(IsDuplex ? "halaman × rangkap, 2 sisi" : "halaman × rangkap");
            if (InputMode == InputModes.Thickness) parts.Add(MaxSize > 0 ? $"menurut tebal (maks {MaxSize})" : "menurut tebal");
            if (PackQty > 0) parts.Add($"paket {PackQty} = {PackPrice:N0}");
            if (!string.IsNullOrWhiteSpace(PriceGroup)) parts.Add("partai: " + PriceGroup);
            if (BonPrice > 0) parts.Add($"bon {BonPrice:N0}");
            return string.Join(" · ", parts);
        }
    }
}

public class PriceTier
{
    public long Id { get; set; }
    public long VariantId { get; set; }
    public long MinQty { get; set; }
    public long Price { get; set; }
}
