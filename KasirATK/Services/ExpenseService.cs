using Dapper;
using KasirATK.Data;
using KasirATK.Models;

namespace KasirATK.Services;

public static class ExpenseService
{
    /// <summary>Kategori yang TIDAK dihitung sebagai biaya operasional di laba (tetapi memengaruhi kas laci).</summary>
    public const string CatStock = "Pembelian stok";
    public const string CatCashIn = "Tambah kas";
    public const string CatOwner = "Ambil kas pemilik";

    public static readonly string[] Categories =
    {
        "Listrik", "Toner / tinta", "Gaji / upah", "Sewa", "Transportasi", "Perawatan mesin",
        "Konsumsi", "Lain-lain", CatStock, CatOwner
    };

    public static bool IsOperating(string category) => category is not (CatStock or CatCashIn or CatOwner);

    public const string SqlList = @"
        SELECT e.id, e.expense_date, e.category, e.description, e.amount, e.from_cash, u.name AS created_by_name
        FROM expenses e LEFT JOIN users u ON u.id = e.created_by
        WHERE e.expense_date >= @a AND e.expense_date <= @b
        ORDER BY e.expense_date DESC, e.id DESC";

    public static List<ExpenseRow> List(DateTime from, DateTime to)
    {
        using var conn = Database.Open();
        return conn.Query<ExpenseRow>(SqlList, new { a = Day.Start(from), b = Day.End(to) }).ToList();
    }

    /// <summary>Catat pengeluaran (waktu = sekarang). fromCash = uang diambil dari laci kas.</summary>
    public static void Add(string category, string? description, long amount, bool fromCash, long userId)
    {
        if (string.IsNullOrWhiteSpace(category)) throw new InvalidOperationException("Pilih kategori pengeluaran.");
        if (amount <= 0) throw new InvalidOperationException("Jumlah harus lebih dari 0.");
        using var conn = Database.Open();
        conn.Execute(@"
            INSERT INTO expenses (expense_date, category, description, amount, from_cash, created_by)
            VALUES (@now, @category, @description, @amount, @fromCash, @userId)",
            new
            {
                now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), category = category.Trim(),
                description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                amount, fromCash = fromCash ? 1 : 0, userId
            });
    }

    /// <summary>Tambah uang ke laci (modal receh, setoran). Disimpan sebagai pengeluaran bernilai minus.</summary>
    public static void AddCashIn(long amount, string? description, long userId)
    {
        if (amount <= 0) throw new InvalidOperationException("Jumlah harus lebih dari 0.");
        using var conn = Database.Open();
        conn.Execute(@"
            INSERT INTO expenses (expense_date, category, description, amount, from_cash, created_by)
            VALUES (@now, @cat, @description, @minus, 1, @userId)",
            new
            {
                now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), cat = CatCashIn,
                description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(), minus = -amount, userId
            });
    }

    /// <summary>Hapus catatan yang salah input. Hanya Pemilik.</summary>
    public static void Delete(long id)
    {
        if (AuthService.CurrentUser?.IsOwner != true) throw new InvalidOperationException("Hanya Pemilik yang boleh menghapus pengeluaran.");
        using var conn = Database.Open();
        conn.Execute("DELETE FROM expenses WHERE id = @id", new { id });
    }
}

/// <summary>Batas awal / akhir hari sebagai teks (format yang sama dengan kolom tanggal di database).</summary>
public static class Day
{
    public static string Start(DateTime d) => d.ToString("yyyy-MM-dd") + " 00:00:00";
    public static string End(DateTime d) => d.ToString("yyyy-MM-dd") + " 23:59:59";
}
