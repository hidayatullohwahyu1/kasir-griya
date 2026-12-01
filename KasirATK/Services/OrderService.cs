using Dapper;
using KasirATK.Data;
using KasirATK.Models;

namespace KasirATK.Services;

public static class OrderService
{
    private class StatusRow
    {
        public string Status { get; set; } = "";
    }

    /// <summary>Membuat pesanan baru (jilid, undangan, spanduk, ...) dengan DP opsional. Mengembalikan nomor pesanan.</summary>
    public static string Create(string customerName, string? phone, string description, long estimate,
                                DateTime? dueDate, long dp, string dpMethod, long userId)
    {
        if (string.IsNullOrWhiteSpace(customerName)) throw new InvalidOperationException("Nama pelanggan wajib diisi.");
        if (string.IsNullOrWhiteSpace(description)) throw new InvalidOperationException("Isi keterangan pesanan.");
        if (estimate < 0 || dp < 0) throw new InvalidOperationException("Nominal tidak boleh negatif.");
        if (estimate > 0 && dp > estimate) throw new InvalidOperationException("DP melebihi estimasi biaya.");
        dpMethod = dpMethod.ToUpperInvariant();
        if (dpMethod is not ("TUNAI" or "TRANSFER" or "QRIS")) throw new InvalidOperationException("Metode bayar DP tidak dikenal.");

        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            var customerId = CustomerService.GetOrCreate(conn, tx, customerName, phone);

            var now = DateTime.Now;
            var nowText = now.ToString("yyyy-MM-dd HH:mm:ss");
            var head = $"PS-{now:yyyyMMdd}-";
            var seq = conn.ExecuteScalar<long>(
                "SELECT IFNULL(MAX(CAST(substr(order_no, -4) AS INTEGER)), 0) + 1 FROM orders WHERE order_no LIKE @like",
                new { like = head + "%" }, tx);
            var orderNo = head + seq.ToString("D4");

            var orderId = conn.ExecuteScalar<long>(@"
                INSERT INTO orders (order_no, created_at, customer_id, description, estimate_total, due_date, status, created_by)
                VALUES (@orderNo, @nowText, @customerId, @description, @estimate, @due, 'DITERIMA', @userId);
                SELECT last_insert_rowid();",
                new
                {
                    orderNo, nowText, customerId, description = description.Trim(), estimate,
                    due = dueDate?.ToString("yyyy-MM-dd"), userId
                }, tx);

            if (dp > 0)
                conn.Execute(@"
                    INSERT INTO payments (order_id, paid_at, method, amount, created_by)
                    VALUES (@orderId, @nowText, @dpMethod, @dp, @userId)",
                    new { orderId, nowText, dpMethod, dp, userId }, tx);

            tx.Commit();
            return orderNo;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    /// <summary>filter: AKTIF (belum diambil/batal), SEMUA, atau salah satu status.</summary>
    public static List<OrderRow> List(string filter, string? query)
    {
        using var conn = Database.Open();
        var q = (query ?? "").Trim();
        return conn.Query<OrderRow>(@"
            SELECT o.id, o.order_no, o.created_at, o.customer_id, c.name AS customer_name, c.phone,
                   o.description, o.estimate_total,
                   IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.order_id = o.id), 0) AS dp_paid,
                   o.due_date, o.status, o.sale_id
            FROM orders o LEFT JOIN customers c ON c.id = o.customer_id
            WHERE (@filter = 'SEMUA'
                   OR (@filter = 'AKTIF' AND o.status IN ('DITERIMA', 'DIKERJAKAN', 'SELESAI'))
                   OR o.status = @filter)
              AND (@q = '' OR o.order_no LIKE @like OR IFNULL(c.name, '') LIKE @like OR o.description LIKE @like)
            ORDER BY CASE WHEN o.due_date IS NULL THEN 1 ELSE 0 END, o.due_date, o.created_at DESC",
            new { filter, q, like = "%" + q + "%" }).ToList();
    }

    /// <summary>Maju satu langkah: Diterima -> Dikerjakan -> Selesai. Pengambilan lewat Kasir.</summary>
    public static string Advance(long orderId)
    {
        using var conn = Database.Open();
        var cur = conn.QuerySingleOrDefault<StatusRow>("SELECT status FROM orders WHERE id = @orderId", new { orderId })
                  ?? throw new InvalidOperationException("Pesanan tidak ditemukan.");

        var next = cur.Status switch
        {
            "DITERIMA" => "DIKERJAKAN",
            "DIKERJAKAN" => "SELESAI",
            _ => throw new InvalidOperationException(cur.Status == "SELESAI"
                ? "Pesanan sudah selesai. Gunakan \"Ambil & bayar\" saat pelanggan mengambil."
                : "Status pesanan ini tidak dapat dimajukan.")
        };
        conn.Execute("UPDATE orders SET status = @next WHERE id = @orderId", new { next, orderId });
        return next;
    }

    /// <summary>Membatalkan pesanan. DP yang sudah masuk dibalik (nilai minus) dan jumlahnya dikembalikan sebagai hasil.</summary>
    public static long Cancel(long orderId, long userId)
    {
        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            var cur = conn.QuerySingleOrDefault<StatusRow>("SELECT status FROM orders WHERE id = @orderId", new { orderId }, tx)
                      ?? throw new InvalidOperationException("Pesanan tidak ditemukan.");
            if (cur.Status is not ("DITERIMA" or "DIKERJAKAN" or "SELESAI"))
                throw new InvalidOperationException("Pesanan ini sudah diambil atau dibatalkan.");

            var dp = conn.ExecuteScalar<long>(
                "SELECT IFNULL(SUM(amount), 0) FROM payments WHERE order_id = @orderId", new { orderId }, tx);

            conn.Execute("UPDATE orders SET status = 'BATAL' WHERE id = @orderId", new { orderId }, tx);
            if (dp > 0)
                conn.Execute(@"
                    INSERT INTO payments (order_id, paid_at, method, amount, created_by)
                    VALUES (@orderId, @now, 'TUNAI', @minus, @userId)",
                    new { orderId, now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), minus = -dp, userId }, tx);

            tx.Commit();
            return dp;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public static (long Count, long Overdue) ActiveSummary()
    {
        using var conn = Database.Open();
        var today = DateTime.Today.ToString("yyyy-MM-dd");
        var count = conn.ExecuteScalar<long>("SELECT COUNT(*) FROM orders WHERE status IN ('DITERIMA','DIKERJAKAN','SELESAI')");
        var overdue = conn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM orders WHERE status IN ('DITERIMA','DIKERJAKAN','SELESAI') AND due_date IS NOT NULL AND due_date < @today",
            new { today });
        return (count, overdue);
    }
}
