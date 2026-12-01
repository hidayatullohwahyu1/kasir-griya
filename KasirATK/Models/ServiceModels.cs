namespace KasirATK.Models;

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
}

public class PriceTier
{
    public long Id { get; set; }
    public long VariantId { get; set; }
    public long MinQty { get; set; }
    public long Price { get; set; }
}
