using Dapper;
using KasirATK.Data;
using KasirATK.Models;

namespace KasirATK.Services;

/// <summary>
/// Kas laci = kas awal + pembayaran TUNAI (termasuk DP/cicilan, dikurangi pengembalian/VOID)
///            - pengeluaran yang diambil dari kas (pengeluaran "Tambah kas" bernilai minus sehingga menambah).
/// Dihitung berdasarkan WAKTU: semua yang terjadi antara jam buka dan jam tutup kas.
/// </summary>
public static class CashService
{
    public const string SqlCashPayments = @"
        SELECT IFNULL(SUM(amount), 0) FROM payments
        WHERE method = 'TUNAI' AND paid_at >= @a AND paid_at <= @b";

    public const string SqlCashExpenses = @"
        SELECT IFNULL(SUM(amount), 0) FROM expenses
        WHERE from_cash = 1 AND expense_date >= @a AND expense_date <= @b";

    public const string SqlShifts = @"
        SELECT s.id, s.opened_at, s.closed_at, u.name AS opened_by_name, s.opening_cash,
               s.expected_cash, s.counted_cash, s.difference, s.note
        FROM cash_shifts s LEFT JOIN users u ON u.id = s.opened_by
        WHERE s.opened_at >= @a AND s.opened_at <= @b
        ORDER BY s.opened_at DESC";

    private const string SqlOpenShift = @"
        SELECT s.id, s.opened_at, s.closed_at, u.name AS opened_by_name, s.opening_cash,
               s.expected_cash, s.counted_cash, s.difference, s.note
        FROM cash_shifts s LEFT JOIN users u ON u.id = s.opened_by
        WHERE s.closed_at IS NULL ORDER BY s.id DESC LIMIT 1";

    public static ShiftRow? GetOpenShift()
    {
        using var conn = Database.Open();
        return conn.QueryFirstOrDefault<ShiftRow>(SqlOpenShift);
    }

    public static List<ShiftRow> ListShifts(DateTime from, DateTime to)
    {
        using var conn = Database.Open();
        return conn.Query<ShiftRow>(SqlShifts, new { a = Day.Start(from), b = Day.End(to) }).ToList();
    }

    /// <summary>Hitung kas yang seharusnya ada di laci untuk shift ini sampai waktu "until".</summary>
    public static CashBreakdown Compute(long openingCash, string openedAt, string until)
    {
        using var conn = Database.Open();
        return Compute(conn, null, openingCash, openedAt, until);
    }

    private static CashBreakdown Compute(Microsoft.Data.Sqlite.SqliteConnection conn, Microsoft.Data.Sqlite.SqliteTransaction? tx,
                                         long openingCash, string openedAt, string until)
    {
        var p = new { a = openedAt, b = until };
        var pay = conn.ExecuteScalar<long>(SqlCashPayments, p, tx);
        var exp = conn.ExecuteScalar<long>(SqlCashExpenses, p, tx);
        return new CashBreakdown(openingCash, pay, exp, openingCash + pay - exp);
    }

    public static long Open(long openingCash, long userId)
    {
        if (openingCash < 0) throw new InvalidOperationException("Kas awal tidak boleh minus.");
        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            if (conn.ExecuteScalar<long>("SELECT COUNT(*) FROM cash_shifts WHERE closed_at IS NULL", transaction: tx) > 0)
                throw new InvalidOperationException("Kas masih terbuka. Tutup kas lebih dulu.");
            var id = conn.ExecuteScalar<long>(@"
                INSERT INTO cash_shifts (opened_at, opened_by, opening_cash) VALUES (@now, @userId, @openingCash);
                SELECT last_insert_rowid();",
                new { now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), userId, openingCash }, tx);
            tx.Commit();
            return id;
        }
        catch { tx.Rollback(); throw; }
    }

    /// <summary>Tutup kas: simpan kas seharusnya, kas dihitung, selisih. Backup otomatis setelahnya.</summary>
    public static (long Expected, long Difference) Close(long shiftId, long countedCash, string? note)
    {
        if (countedCash < 0) throw new InvalidOperationException("Uang hasil hitung tidak boleh minus.");
        long expected, diff;
        using (var conn = Database.Open())
        using (var tx = conn.BeginTransaction())
        {
            try
            {
                var s = conn.QuerySingleOrDefault<ShiftRow>(
                    "SELECT id, opened_at, closed_at, opening_cash FROM cash_shifts WHERE id = @shiftId", new { shiftId }, tx)
                    ?? throw new InvalidOperationException("Data kas tidak ditemukan.");
                if (s.ClosedAt != null) throw new InvalidOperationException("Kas ini sudah ditutup.");

                var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                expected = Compute(conn, tx, s.OpeningCash, s.OpenedAt, now).Expected;
                diff = countedCash - expected;
                conn.Execute(@"
                    UPDATE cash_shifts SET closed_at = @now, expected_cash = @expected, counted_cash = @countedCash,
                                           difference = @diff, note = @note WHERE id = @shiftId",
                    new { now, expected, countedCash, diff, note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(), shiftId }, tx);
                tx.Commit();
            }
            catch { tx.Rollback(); throw; }
        }

        BackupService.RunAll("tutup-kas");   // tidak pernah melempar error; peringatan ada di BackupService.LastWarning
        return (expected, diff);
    }
}
