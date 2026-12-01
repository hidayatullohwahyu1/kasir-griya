using System.Globalization;

namespace KasirATK.Helpers;

public static class CurrencyHelper
{
    private static readonly CultureInfo Id = new("id-ID");

    public static string Format(long value) => "Rp " + value.ToString("N0", Id);

    public static string Number(long value) => value.ToString("N0", Id);

    /// <summary>Ambil angka dari teks seperti "Rp 12.500" atau "12500". Hanya bilangan bulat tak negatif.</summary>
    public static bool TryParse(string? text, out long value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var digits = new string(text.Where(char.IsDigit).ToArray());
        return digits.Length > 0 && long.TryParse(digits, out value);
    }
}
