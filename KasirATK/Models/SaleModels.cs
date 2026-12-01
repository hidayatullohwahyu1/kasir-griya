namespace KasirATK.Models;

public record SaleResult(long SaleId, string InvoiceNo, long Total, long Change, long Remaining);

/// <summary>Permintaan penyimpanan satu nota.</summary>
public class SaleRequest
{
    public IReadOnlyList<CartLine> Lines { get; init; } = Array.Empty<CartLine>();
    public long Discount { get; init; }
    public string Method { get; init; } = "TUNAI";
    public long Received { get; init; }          // uang yang diserahkan pelanggan (tunai)
    public long? PaidNow { get; init; }          // jumlah yang dibayar sekarang; null = lunas
    public long? CustomerId { get; init; }
    public long? OrderId { get; init; }          // jika nota berasal dari pengambilan pesanan
    public bool AllowNegative { get; init; }
    public long UserId { get; init; }
}

public class SaleRow
{
    public long Id { get; set; }
    public string InvoiceNo { get; set; } = "";
    public string SaleDate { get; set; } = "";
    public long Subtotal { get; set; }
    public long Discount { get; set; }
    public long Total { get; set; }
    public string PaymentStatus { get; set; } = "";
    public string Status { get; set; } = "";
    public string? VoidReason { get; set; }
    public string CashierName { get; set; } = "";
    public string? CustomerName { get; set; }
    public long PaidAmount { get; set; }
    public long Remaining => Status == "SELESAI" ? Total - PaidAmount : 0;
}

public class SaleItemRow
{
    public string ItemName { get; set; } = "";
    public string UnitName { get; set; } = "";
    public long Quantity { get; set; }
    public long UnitPrice { get; set; }
    public long LineTotal { get; set; }
}

public class InsufficientStockException : Exception
{
    public List<string> Problems { get; }
    public InsufficientStockException(List<string> problems) : base("Stok tidak cukup.")
    {
        Problems = problems;
    }
}
