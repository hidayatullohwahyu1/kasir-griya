namespace KasirATK.Models;

public class Customer
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
}

public class CustomerRow : Customer
{
    public long Debt { get; set; }                       // total piutang pelanggan
}

public class OrderRow
{
    public long Id { get; set; }
    public string OrderNo { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public long? CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string? Phone { get; set; }
    public string Description { get; set; } = "";
    public long EstimateTotal { get; set; }
    public long DpPaid { get; set; }
    public string? DueDate { get; set; }
    public string Status { get; set; } = "";
    public long? SaleId { get; set; }

    public long Remaining => Math.Max(EstimateTotal - DpPaid, 0);

    public string StatusLabel => Status switch
    {
        "DITERIMA" => "Diterima",
        "DIKERJAKAN" => "Dikerjakan",
        "SELESAI" => "Selesai (siap diambil)",
        "DIAMBIL" => "Diambil",
        "BATAL" => "Batal",
        _ => Status
    };

    public bool IsActive => Status is "DITERIMA" or "DIKERJAKAN" or "SELESAI";
}

public class ReceivableRow
{
    public long SaleId { get; set; }
    public string InvoiceNo { get; set; } = "";
    public string SaleDate { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string? Phone { get; set; }
    public long Total { get; set; }
    public long Paid { get; set; }
    public long Remaining => Total - Paid;
}
