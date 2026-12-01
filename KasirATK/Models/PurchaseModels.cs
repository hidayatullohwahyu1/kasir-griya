namespace KasirATK.Models;

public class PurchaseLine
{
    public long ProductId { get; set; }
    public string ItemName { get; set; } = "";
    public string UnitName { get; set; } = "";
    public long Quantity { get; set; } = 1;
    public long QtyInBase { get; set; } = 1;
    public long UnitPrice { get; set; }                 // harga beli per satuan yang dibeli
    public long LineTotal => Quantity * UnitPrice;
    public long BaseQty => Quantity * QtyInBase;

    public Product? Product { get; set; }
    public List<ProductUnit> Units { get; set; } = new();
}

/// <summary>Salinan pembelian yang belum disimpan (untuk pemulihan setelah listrik padam).</summary>
public class PurchaseDraft
{
    public string Supplier { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public string Note { get; set; } = "";
    public DateTime SavedAt { get; set; } = DateTime.Now;
    public List<PurchaseDraftLine> Lines { get; set; } = new();
}

public class PurchaseDraftLine
{
    public long ProductId { get; set; }
    public string Sku { get; set; } = "";
    public string ItemName { get; set; } = "";
    public string UnitName { get; set; } = "";
    public long Quantity { get; set; }
    public long QtyInBase { get; set; } = 1;
    public long UnitPrice { get; set; }
}

public class PurchaseRow
{
    public long Id { get; set; }
    public string PurchaseNo { get; set; } = "";
    public string PurchaseDate { get; set; } = "";
    public string? SupplierName { get; set; }
    public long Total { get; set; }
    public string? Note { get; set; }
    public string UserName { get; set; } = "";
}

public class PurchaseItemRow
{
    public string ItemName { get; set; } = "";
    public string UnitName { get; set; } = "";
    public long Quantity { get; set; }
    public long UnitPrice { get; set; }
    public long LineTotal { get; set; }
}

public class OpnameRow
{
    public long ProductId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string BaseUnit { get; set; } = "";
    public long SystemStock { get; set; }
    public long? Counted { get; set; }                  // hasil hitung fisik; kosong = tidak dihitung
    public long? Difference => Counted.HasValue ? Counted.Value - SystemStock : null;
}

public class MoveRow
{
    public long Id { get; set; }
    public string MovedAt { get; set; } = "";
    public string Type { get; set; } = "";
    public long QtyChange { get; set; }
    public string? Note { get; set; }
    public string? UserName { get; set; }
    public long Saldo { get; set; }

    public string TypeLabel => Type switch
    {
        "PURCHASE" => "Pembelian",
        "SALE" => "Penjualan",
        "SERVICE_USE" => "Bahan jasa",
        "VOID" => "Batal nota",
        "ADJUSTMENT" => "Penyesuaian",
        "OPNAME" => "Opname",
        _ => Type
    };
}
