using System.Drawing.Printing;
using Dapper;
using KasirATK.Data;
using KasirATK.Helpers;

namespace KasirATK.Services;

/// <summary>Membuat teks nota (monospace) dan mencetaknya ke printer thermal 58/80 mm.</summary>
public static class ReceiptService
{
    private class ReceiptSale
    {
        public string InvoiceNo { get; set; } = "";
        public string SaleDate { get; set; } = "";
        public long Subtotal { get; set; }
        public long Discount { get; set; }
        public long Total { get; set; }
        public string Status { get; set; } = "";
        public string? CashierName { get; set; }
        public string? CustomerName { get; set; }
        public long? CashReceived { get; set; }
        public long? ChangeGiven { get; set; }
        public long Paid { get; set; }
    }

    public static int WidthMm
    {
        get => SettingsService.Get("receipt_width_mm") == "80" ? 80 : 58;
    }

    /// <summary>58 mm = 32 karakter, 80 mm = 48 karakter.</summary>
    public static int CharsPerLine(int widthMm) => widthMm == 80 ? 48 : 32;

    // ------------------------------------------------------------------ isi nota

    public static List<string> Build(long saleId)
    {
        var chars = CharsPerLine(WidthMm);
        using var conn = Database.Open();
        var s = conn.QuerySingleOrDefault<ReceiptSale>(@"
            SELECT s.invoice_no, s.sale_date, s.subtotal, s.discount, s.total, s.status, u.name AS cashier_name,
                   c.name AS customer_name, s.cash_received, s.change_given,
                   IFNULL((SELECT SUM(p.amount) FROM payments p WHERE p.sale_id = s.id), 0) AS paid
            FROM sales s LEFT JOIN users u ON u.id = s.created_by LEFT JOIN customers c ON c.id = s.customer_id
            WHERE s.id = @saleId", new { saleId }) ?? throw new InvalidOperationException("Nota tidak ditemukan.");
        var items = SalesService.GetItems(saleId);

        var name = SettingsService.Get("store_name") ?? "";
        var address = SettingsService.Get("store_address") ?? "";
        var phone = SettingsService.Get("store_phone") ?? "";
        var footer = SettingsService.Get("receipt_footer") ?? "";

        var L = new List<string>();
        foreach (var t in Wrap(name.ToUpperInvariant(), chars)) L.Add(Center(t, chars));
        if (address.Trim().Length > 0) foreach (var t in Wrap(address, chars)) L.Add(Center(t, chars));
        if (phone.Trim().Length > 0) L.Add(Center("Telp " + phone.Trim(), chars));
        L.Add(new string('-', chars));
        if (s.Status == "VOID") { L.Add(Center("*** NOTA DIBATALKAN (VOID) ***", chars)); L.Add(new string('-', chars)); }

        L.Add(s.InvoiceNo);
        var date = DateTime.TryParse(s.SaleDate, out var d) ? d.ToString("dd/MM/yyyy HH:mm") : s.SaleDate;
        L.Add(date);
        if (!string.IsNullOrWhiteSpace(s.CashierName)) L.Add("Kasir: " + s.CashierName);
        if (!string.IsNullOrWhiteSpace(s.CustomerName)) L.Add("Pelanggan: " + s.CustomerName);
        L.Add(new string('-', chars));

        foreach (var it in items)
        {
            foreach (var t in Wrap(it.ItemName, chars)) L.Add(t);
            L.Add(Two($"  {CurrencyHelper.Number(it.Quantity)} {it.UnitName} x {CurrencyHelper.Number(it.UnitPrice)}", CurrencyHelper.Number(it.LineTotal), chars));
        }
        L.Add(new string('-', chars));

        if (s.Discount > 0)
        {
            L.Add(Two("Subtotal", CurrencyHelper.Number(s.Subtotal), chars));
            L.Add(Two("Diskon", "-" + CurrencyHelper.Number(s.Discount), chars));
        }
        L.Add(Two("TOTAL", CurrencyHelper.Number(s.Total), chars));

        if (s.Status != "VOID")
        {
            L.Add(Two("Dibayar", CurrencyHelper.Number(s.Paid), chars));
            if (s.CashReceived is long cr && cr > 0)
            {
                L.Add(Two("Tunai diterima", CurrencyHelper.Number(cr), chars));
                L.Add(Two("Kembali", CurrencyHelper.Number(s.ChangeGiven ?? 0), chars));
            }
            var rest = s.Total - s.Paid;
            if (rest > 0)
            {
                L.Add(new string('-', chars));
                L.Add(Two("SISA / PIUTANG", CurrencyHelper.Number(rest), chars));
                L.Add(Center("BELUM LUNAS", chars));
            }
        }

        L.Add(new string('-', chars));
        foreach (var t in Wrap(footer, chars)) L.Add(Center(t, chars));
        L.Add(""); L.Add(""); L.Add("");     // ruang untuk sobekan kertas
        return L;
    }

    public static List<string> BuildSample()
    {
        var chars = CharsPerLine(WidthMm);
        var L = new List<string>
        {
            Center("TES CETAK", chars), new string('-', chars),
            "12345678901234567890123456789012345678901234567890".Substring(0, chars),
            Two("Kiri", "Kanan", chars), Two("  3 lembar x 300", "900", chars),
            Center("Jika semua rapi, printer siap.", chars), "", "", ""
        };
        return L;
    }

    // ------------------------------------------------------------------ pemformatan

    public static string Center(string text, int width)
    {
        text = text.Trim();
        if (text.Length >= width) return text;
        return new string(' ', (width - text.Length) / 2) + text;
    }

    /// <summary>Kiri dan kanan dalam satu baris; bila terlalu panjang, bagian kiri dipotong.</summary>
    public static string Two(string left, string right, int width)
    {
        int space = width - right.Length - 1;
        if (space < 1) return left + " " + right;
        if (left.Length > space) left = left.Substring(0, space);
        return left.PadRight(width - right.Length) + right;
    }

    public static IEnumerable<string> Wrap(string text, int width)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) yield break;
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var w = word;
            while (w.Length > width)             // kata lebih panjang dari satu baris
            {
                if (line.Length > 0) { yield return line; line = ""; }
                yield return w.Substring(0, width);
                w = w.Substring(width);
            }
            if (line.Length == 0) line = w;
            else if (line.Length + 1 + w.Length <= width) line += " " + w;
            else { yield return line; line = w; }
        }
        if (line.Length > 0) yield return line;
    }

    // ------------------------------------------------------------------ cetak

    public static string[] InstalledPrinters()
    {
        var list = new List<string>();
        foreach (string p in PrinterSettings.InstalledPrinters) list.Add(p);
        return list.ToArray();
    }

    /// <summary>Cetak nota. Melempar error bila printer bermasalah; pemanggil menampilkan pesan (transaksi sudah aman tersimpan).</summary>
    public static string PrintSale(long saleId) => Print(Build(saleId));

    /// <summary>
    /// Kirim nota ke printer (tanpa kotak pilihan printer). Mengembalikan nama printer yang dipakai,
    /// untuk pesan "Nota dikirim ke printer ...". Terkirim ke antrean Windows belum berarti kertas sudah keluar.
    /// </summary>
    public static string Print(IReadOnlyList<string> lines, string? printerName = null, PrintController? controller = null)
    {
        var widthMm = WidthMm;
        var chars = CharsPerLine(widthMm);
        var printer = (printerName ?? CurrentPrinter()).Trim();

        using var doc = new PrintDocument { DocumentName = "Nota" };
        if (controller != null) doc.PrintController = controller;   // mis. PreviewPrintController untuk uji tanpa kertas
        if (printer.Length > 0) doc.PrinterSettings.PrinterName = printer;
        if (!doc.PrinterSettings.IsValid)
            throw new InvalidOperationException(printer.Length > 0
                ? $"Printer \"{printer}\" tidak ditemukan. Periksa kabel/driver atau pilih printer lain di Pengaturan."
                : "Tidak ada printer default Windows. Pasang printer atau pilih printer di Pengaturan.");

        doc.DefaultPageSettings.Margins = new Margins(8, 8, 8, 8);   // seperseratus inci

        int index = 0;
        doc.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            // Printer thermal 58 mm melaporkan kertas 58 mm, tetapi kepala cetaknya hanya ±48 mm (PrintableArea).
            // Memakai lebar kertas penuh membuat kolom kanan (harga) terpotong. Jadi pakai area cetak yang
            // sebenarnya; koordinat Graphics dimulai dari tepi area cetak (bukan tepi kertas).
            var area = e.PageSettings.PrintableArea;
            const float pad = 2f;
            var bounds = area.Width > 20 && area.Height > 20
                ? new RectangleF(pad, pad, area.Width - 2 * pad, area.Height - 2 * pad)
                : new RectangleF(e.MarginBounds.Left, e.MarginBounds.Top, e.MarginBounds.Width, e.MarginBounds.Height);
            // Cari ukuran huruf terbesar sehingga satu baris penuh (chars karakter) muat di lebar cetak.
            float size = 9f;
            var fmt = StringFormat.GenericTypographic;
            var probe = new string('W', chars);
            Font font;
            while (true)
            {
                font = new Font("Consolas", size);
                if (g.MeasureString(probe, font, 10000, fmt).Width <= bounds.Width || size <= 5f) break;
                font.Dispose();
                size -= 0.25f;
            }

            float lineH = font.GetHeight(g);
            float y = bounds.Top;
            using (font)
            {
                while (index < lines.Count)
                {
                    if (y + lineH > bounds.Bottom && y > bounds.Top) { e.HasMorePages = true; return; }
                    g.DrawString(lines[index], font, Brushes.Black, bounds.Left, y, fmt);
                    y += lineH;
                    index++;
                }
            }
            e.HasMorePages = false;
        };
        doc.Print();
        return doc.PrinterSettings.PrinterName;
    }

    /// <summary>
    /// Printer nota yang sedang dipakai: pilihan di Pengaturan. Bila kosong: printer thermal (nama memuat "POS")
    /// bila ada, baru printer default Windows. Jadi nota tidak ikut ke printer kantor hanya karena default Windows berubah.
    /// </summary>
    public static string CurrentPrinter()
    {
        var p = (SettingsService.Get("printer_name") ?? "").Trim();
        if (p.Length > 0) return p;
        var thermal = InstalledPrinters().FirstOrDefault(x => x.Contains("POS", StringComparison.OrdinalIgnoreCase));
        return thermal ?? new PrinterSettings().PrinterName;     // printer default Windows
    }

    /// <summary>Printer nota dikunci di Pengaturan: layar nota tidak bisa mengganti printer.</summary>
    public static bool IsPrinterLocked =>
        SettingsService.Get("printer_locked") == "1" && (SettingsService.Get("printer_name") ?? "").Trim().Length > 0;

    /// <summary>Pesan setelah nota terkirim ke printer.</summary>
    public static string SentMessage(string printer) =>
        $"Nota dikirim ke printer \"{printer}\".\n\nBila kertas tidak keluar: periksa printer menyala, kertas terpasang, dan kabel USB.";
}
