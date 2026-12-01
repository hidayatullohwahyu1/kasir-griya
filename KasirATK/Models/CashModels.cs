namespace KasirATK.Models;

public class ShiftRow
{
    public long Id { get; set; }
    public string OpenedAt { get; set; } = "";
    public string? ClosedAt { get; set; }
    public string OpenedByName { get; set; } = "";
    public long OpeningCash { get; set; }
    public long? ExpectedCash { get; set; }
    public long? CountedCash { get; set; }
    public long? Difference { get; set; }
    public string? Note { get; set; }
    public bool IsOpen => ClosedAt == null;
}

public class ExpenseRow
{
    public long Id { get; set; }
    public string ExpenseDate { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Description { get; set; }
    public long Amount { get; set; }
    public bool FromCash { get; set; }
    public string CreatedByName { get; set; } = "";
}

/// <summary>Rincian perhitungan kas laci untuk satu rentang waktu.</summary>
public record CashBreakdown(long Opening, long CashPayments, long CashExpenses, long Expected);
