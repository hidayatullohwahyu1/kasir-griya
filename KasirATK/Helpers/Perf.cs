using System.Diagnostics;

namespace KasirATK.Helpers;

/// <summary>
/// Pencatat waktu ringan untuk mengukur kecepatan di PC toko. Mati secara bawaan (tanpa biaya).
/// Nyalakan dengan membuat berkas kosong "perf.on" di folder data (%LOCALAPPDATA%\KasirATK) atau
/// variabel lingkungan KASIR_PERF=1. Hasil ditulis ke "perf.log" di folder yang sama.
/// </summary>
public static class Perf
{
    private static bool? _on;

    public static bool On => _on ??= Environment.GetEnvironmentVariable("KASIR_PERF") == "1"
                                     || File.Exists(Path.Combine(Data.Database.DataDir, "perf.on"));

    /// <summary>Waktu sejak proses dimulai (ms): untuk tonggak seperti "login tampil".</summary>
    public static void Mark(string what)
    {
        if (!On) return;
        var ms = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
        Write($"{what,-28} {ms,8:0} ms sejak program mulai");
    }

    /// <summary>Mengukur lama satu langkah: <c>using (Perf.Time("dashboard")) { ... }</c>.</summary>
    public static IDisposable? Time(string what) => On ? new Timer(what) : null;

    private sealed class Timer(string what) : IDisposable
    {
        private readonly Stopwatch _sw = Stopwatch.StartNew();
        public void Dispose() => Write($"{what,-28} {_sw.Elapsed.TotalMilliseconds,8:0.0} ms");
    }

    private static void Write(string line)
    {
        try { File.AppendAllText(Path.Combine(Data.Database.DataDir, "perf.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {line}\r\n"); }
        catch { /* pengukuran tidak boleh mengganggu kasir */ }
    }
}
