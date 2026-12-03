namespace KasirATK.Models;

/// <summary>Satu baris di keranjang kasir (barang atau jasa).</summary>
public class CartLine
{
    public string ItemType { get; set; } = "PRODUCT";   // PRODUCT atau SERVICE
    public long? ProductId { get; set; }
    public long? VariantId { get; set; }

    public string ItemName { get; set; } = "";
    public string UnitName { get; set; } = "";
    public long Quantity { get; set; } = 1;
    public long QtyInBase { get; set; } = 1;            // isi satuan jual dalam satuan terkecil (barang)
    public long UnitPrice { get; set; }
    public long UnitCost { get; set; }
    public long LineTotal { get; set; }
    public long? OverridePrice { get; set; }            // harga manual (hanya Pemilik)
    public bool IsManual { get; set; }                  // item bebas (nama dan harga diketik / dari pesanan)

    // Barang
    public Product? Product { get; set; }
    public List<ProductUnit> Units { get; set; } = new();

    // Jasa
    public List<PriceTier> Tiers { get; set; } = new();
    public long? MaterialProductId { get; set; }
    public long MaterialQty { get; set; }

    // Aturan harga jasa (lihat PricingService.PriceCart)
    public string BaseName { get; set; } = "";          // nama tanpa rincian harga, mis. "Fotokopi 1 sisi"
    public string InputMode { get; set; } = InputModes.Qty;
    public string? PriceGroup { get; set; }
    public long PackQty { get; set; }
    public long PackPrice { get; set; }
    public long Size { get; set; }                      // THICKNESS: tebal dokumen (lembar)
    public long BonPrice { get; set; }                  // harga per satuan bila nota bon (0 = harga biasa)
    public bool Bon { get; set; }                       // nota bon (ada sisa utang): pakai BonPrice, tanpa paket/partai

    /// <summary>
    /// Keterangan baris, mis. nama dokumen "Perbup 38". Tampil di depan nama di keranjang dan nota.
    /// Baris dengan keterangan berbeda tidak digabung, sehingga rincian per dokumen terlihat di kuitansi.
    /// </summary>
    public string Note { get; set; } = "";

    /// <summary>Nama dengan keterangan di depannya: "Perbup 38 - Fotokopi 1 sisi".</summary>
    public string Label(string name) => string.IsNullOrWhiteSpace(Note) ? name : $"{Note.Trim()} - {name}";

    /// <summary>Keterangan sama (tanpa membedakan huruf besar/kecil dan spasi tepi).</summary>
    public bool SameNote(string? note) =>
        string.Equals(Note.Trim(), (note ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Jumlah dalam satuan terkecil untuk barang.</summary>
    public long BaseQty => Quantity * QtyInBase;

    public bool IsTieredService => ItemType == "SERVICE" && !IsManual && Tiers.Count > 0;

    /// <summary>Salinan dangkal (untuk menghitung perkiraan harga tanpa mengubah keranjang).</summary>
    public CartLine Clone() => (CartLine)MemberwiseClone();

    /// <summary>Hitung ulang satu baris tanpa melihat baris lain. Untuk seluruh keranjang pakai PricingService.PriceCart.</summary>
    public void Recalculate(Services.TierMode mode) => Services.PricingService.PriceCart(new[] { this }, mode);
}
