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

    /// <summary>Jumlah dalam satuan terkecil untuk barang.</summary>
    public long BaseQty => Quantity * QtyInBase;

    public void Recalculate(Services.TierMode mode)
    {
        if (IsManual)
        {
            LineTotal = Quantity * UnitPrice;
        }
        else if (OverridePrice.HasValue)
        {
            UnitPrice = OverridePrice.Value;
            LineTotal = Quantity * UnitPrice;
        }
        else if (ItemType == "SERVICE")
        {
            var r = Services.PricingService.Calculate(Tiers, Quantity, mode);
            UnitPrice = r.UnitPrice;
            LineTotal = r.Total;      // total dari PricingService, bukan UnitPrice x Quantity (hindari selisih pembulatan)
        }
        else
        {
            LineTotal = Quantity * UnitPrice;
        }
    }
}
