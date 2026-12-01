using System.Text.Json;
using KasirATK.Data;

namespace KasirATK.Services;

/// <summary>
/// Menyimpan pekerjaan yang BELUM disimpan (mis. daftar pembelian yang sedang diketik) ke file kecil
/// di folder data, supaya bisa dipulihkan bila listrik padam atau program tertutup mendadak.
/// File ditulis lewat file sementara lalu diganti (atomik) dan dipaksa ke disk, jadi tidak setengah jadi.
/// Draft BUKAN transaksi: stok dan laporan baru berubah setelah tombol Simpan ditekan.
/// </summary>
public static class DraftService
{
    private static string Dir => Path.Combine(Database.DataDir, "Draft");
    private static string PathOf(string name) => Path.Combine(Dir, name + ".json");

    public static void Save<T>(string name, T data)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var final = PathOf(name);
            var tmp = final + ".tmp";
            var bytes = JsonSerializer.SerializeToUtf8Bytes(data);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);                       // paksa benar-benar tertulis ke disk
            }
            File.Move(tmp, final, true);
        }
        catch { /* draft hanya pengaman; kegagalan tidak boleh mengganggu pekerjaan */ }
    }

    public static T? Load<T>(string name) where T : class
    {
        try
        {
            var p = PathOf(name);
            return File.Exists(p) ? JsonSerializer.Deserialize<T>(File.ReadAllText(p)) : null;
        }
        catch { return null; }
    }

    public static void Delete(string name)
    {
        try { File.Delete(PathOf(name)); } catch { }
    }
}
