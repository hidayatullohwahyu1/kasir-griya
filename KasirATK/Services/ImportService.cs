using ClosedXML.Excel;
using Dapper;
using KasirATK.Data;
using KasirATK.Helpers;
using Microsoft.Data.Sqlite;

namespace KasirATK.Services;

public record ImportResult(int Added, List<string> Skipped);

/// <summary>Impor barang awal dari Excel (satu sheet, baris 1 = judul kolom).</summary>
public static class ImportService
{
    public static readonly string[] Headers =
    {
        "Kode (opsional)", "Nama barang", "Kategori", "Satuan terkecil",
        "Harga beli per satuan", "Harga jual per satuan", "Stok awal", "Stok minimum"
    };

    public static void CreateTemplate(string path)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Barang");
        for (int i = 0; i < Headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = Headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
        }

        // contoh (hapus baris contoh sebelum mengisi data asli)
        ws.Cell(2, 2).Value = "Pulpen Standard AE7 hitam";
        ws.Cell(2, 3).Value = "Alat Tulis";
        ws.Cell(2, 4).Value = "pcs";
        ws.Cell(2, 5).Value = 1500;
        ws.Cell(2, 6).Value = 2500;
        ws.Cell(2, 7).Value = 24;
        ws.Cell(2, 8).Value = 6;

        ws.Cell(3, 2).Value = "Kertas A4 80gr";
        ws.Cell(3, 3).Value = "Kertas";
        ws.Cell(3, 4).Value = "lembar";
        ws.Cell(3, 5).Value = 450;
        ws.Cell(3, 6).Value = 600;
        ws.Cell(3, 7).Value = 2500;
        ws.Cell(3, 8).Value = 500;

        ws.Columns().AdjustToContents();
        wb.SaveAs(path);
    }

    public static ImportResult Import(string path, long userId)
    {
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheet(1);
        int last = ws.LastRowUsed()?.RowNumber() ?? 1;

        var skipped = new List<string>();
        int added = 0;

        using var conn = Database.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            var when = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            for (int r = 2; r <= last; r++)
            {
                var sku = ws.Cell(r, 1).GetString().Trim();
                var name = ws.Cell(r, 2).GetString().Trim();
                var category = ws.Cell(r, 3).GetString().Trim();
                var unit = ws.Cell(r, 4).GetString().Trim();

                bool blank = sku.Length == 0 && name.Length == 0 && category.Length == 0 && unit.Length == 0;
                if (blank) continue;

                if (name.Length == 0) { skipped.Add($"Baris {r}: nama barang kosong"); continue; }
                if (unit.Length == 0) { skipped.Add($"Baris {r} ({name}): satuan kosong"); continue; }
                if (!ReadLong(ws.Cell(r, 5), out var cost)) { skipped.Add($"Baris {r} ({name}): harga beli bukan angka"); continue; }
                if (!ReadLong(ws.Cell(r, 6), out var sell)) { skipped.Add($"Baris {r} ({name}): harga jual bukan angka"); continue; }
                if (!ReadLong(ws.Cell(r, 7), out var stock)) { skipped.Add($"Baris {r} ({name}): stok awal bukan angka"); continue; }
                if (!ReadLong(ws.Cell(r, 8), out var min)) { skipped.Add($"Baris {r} ({name}): stok minimum bukan angka"); continue; }

                if (conn.ExecuteScalar<long>("SELECT COUNT(*) FROM products WHERE name = @name COLLATE NOCASE", new { name }, tx) > 0)
                { skipped.Add($"Baris {r} ({name}): nama sudah ada"); continue; }

                if (sku.Length == 0)
                {
                    var next = conn.ExecuteScalar<long>("SELECT IFNULL(MAX(id), 0) + 1 FROM products", transaction: tx);
                    sku = "BRG-" + next.ToString("D4");
                }
                else if (conn.ExecuteScalar<long>("SELECT COUNT(*) FROM products WHERE sku = @sku", new { sku }, tx) > 0)
                { skipped.Add($"Baris {r} ({name}): kode {sku} sudah dipakai"); continue; }

                long? categoryId = null;
                if (category.Length > 0)
                {
                    categoryId = conn.ExecuteScalar<long?>("SELECT id FROM categories WHERE name = @category COLLATE NOCASE", new { category }, tx);
                    categoryId ??= conn.ExecuteScalar<long>("INSERT INTO categories (name) VALUES (@category); SELECT last_insert_rowid();", new { category }, tx);
                }

                try
                {
                    var id = conn.ExecuteScalar<long>(@"
                        INSERT INTO products (sku, name, category_id, base_unit, sell_price, avg_cost, stock, min_stock, is_active)
                        VALUES (@sku, @name, @categoryId, @unit, @sell, @cost, @stock, @min, 1);
                        SELECT last_insert_rowid();",
                        new { sku, name, categoryId, unit, sell, cost, stock, min }, tx);

                    if (stock > 0)
                        conn.Execute(@"
                            INSERT INTO stock_movements (product_id, moved_at, type, qty_change, ref_type, note, created_by)
                            VALUES (@id, @when, 'ADJUSTMENT', @stock, 'manual', 'Stok awal (impor Excel)', @userId)",
                            new { id, when, stock, userId }, tx);
                    added++;
                }
                catch (SqliteException ex)
                {
                    skipped.Add($"Baris {r} ({name}): ditolak database ({ex.Message})");
                }
            }

            tx.Commit();
            return new ImportResult(added, skipped);
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    /// <summary>Sel kosong dianggap 0. Angka desimal dibulatkan. Teks seperti "Rp 1.500" juga dibaca.</summary>
    private static bool ReadLong(IXLCell cell, out long value)
    {
        value = 0;
        if (cell.IsEmpty()) return true;
        if (cell.TryGetValue<double>(out var d))
        {
            value = (long)Math.Round(d, MidpointRounding.AwayFromZero);
            return value >= 0;
        }
        return CurrencyHelper.TryParse(cell.GetString(), out value);
    }
}
