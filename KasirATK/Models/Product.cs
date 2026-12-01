namespace KasirATK.Models;

public class Product
{
    public long Id { get; set; }
    public string Sku { get; set; } = "";
    public string? Barcode { get; set; }
    public string Name { get; set; } = "";
    public long? CategoryId { get; set; }
    public string? CategoryName { get; set; }       // hanya untuk tampilan
    public string BaseUnit { get; set; } = "pcs";   // satuan terkecil
    public long SellPrice { get; set; }             // per satuan terkecil
    public long AvgCost { get; set; }               // HPP rata-rata per satuan terkecil
    public long Stock { get; set; }                 // dalam satuan terkecil
    public long MinStock { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ProductUnit
{
    public long Id { get; set; }
    public long ProductId { get; set; }
    public string UnitName { get; set; } = "";
    public long QtyInBase { get; set; }
    public long SellPrice { get; set; }             // harga per satuan ini
}

public class Category
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
}
