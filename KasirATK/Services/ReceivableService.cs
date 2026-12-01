using Dapper;
using KasirATK.Data;
using KasirATK.Models;

namespace KasirATK.Services;

/// <summary>Piutang: nota yang belum lunas, penerimaan cicilan/pelunasan.</summary>
public static class ReceivableService
{
    private class SaleStatusRow
    {
        public long Total { get; set; }
        public string Status { get; set; } = "";
    }

    public static List<ReceivableRow> ListOpen(string? query)
    {
        using var conn = Database.Open();
        var q = (query ?? "").Trim();
        return conn.Query<ReceivableRow>(@"
            SELECT s.id AS sale_id, s.invoice_no, s.sale_date, IFNULL(c.name, '(tanpa nama)') AS customer_name, c.phone, s.total,
                   IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.sale_id = s.id), 0) AS paid
            FROM sales s LEFT JOIN customers c ON c.id = s.customer_id
            WHERE s.status = 'SELESAI' AND s.payment_status <> 'LUNAS'
              AND (@q = '' OR s.invoice_no LIKE @like OR IFNULL(c.name, '') LIKE @like)
            ORDER BY s.sale_date",
            new { q, like = "%" + q + "%" }).ToList();
    }

    public static (long Count, long Total) Summary()
    {
        var list = ListOpen(null);
        return (list.Count, list.Sum(r => r.Remaining));
    }

    /// <summary>Menerima pembayaran untuk satu nota. Mengembalikan sisa piutang setelah pembayaran.</summary>
    public static long AddPayment(long saleId, string method, long amount, long userId)
    {
        method = method.ToUpperInvariant();
        if (method is not ("TUNAI" or "TRANSFER" or "QRIS")) throw new InvalidOperationException("Metode bayar tidak dikenal.");
        if (amount <= 0) throw new InvalidOperationException("Jumlah pembayaran harus lebih dari 0.");

        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            var sale = conn.QuerySingleOrDefault<SaleStatusRow>(
                "SELECT total, status FROM sales WHERE id = @saleId", new { saleId }, tx)
                ?? throw new InvalidOperationException("Nota tidak ditemukan.");
            if (sale.Status != "SELESAI") throw new InvalidOperationException("Nota ini sudah dibatalkan.");

            var paid = conn.ExecuteScalar<long>("SELECT IFNULL(SUM(amount), 0) FROM payments WHERE sale_id = @saleId", new { saleId }, tx);
            var remaining = sale.Total - paid;
            if (remaining <= 0) throw new InvalidOperationException("Nota ini sudah lunas.");
            if (amount > remaining) throw new InvalidOperationException($"Pembayaran melebihi sisa piutang (sisa {remaining:N0}).");

            conn.Execute(@"
                INSERT INTO payments (sale_id, paid_at, method, amount, created_by)
                VALUES (@saleId, @now, @method, @amount, @userId)",
                new { saleId, now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), method, amount, userId }, tx);

            var left = remaining - amount;
            conn.Execute("UPDATE sales SET payment_status = @st WHERE id = @saleId",
                new { st = left == 0 ? "LUNAS" : "SEBAGIAN", saleId }, tx);

            tx.Commit();
            return left;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}
