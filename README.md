# Kasir Griya — Aplikasi Kasir ATK & Fotokopi

Aplikasi kasir desktop Windows untuk toko ATK & fotokopi: kasir (barang + jasa fotokopi bertarif bertingkat),
pesanan, piutang, pelanggan, stok & opname, pembelian, kas harian, pengeluaran, laporan Excel, dan backup.

**100% offline.** Tidak butuh internet. Semua data tersimpan di PC toko (SQLite).

## Pasang di PC toko (tanpa internet)
1. Di PC pengembang, buat paket:
   ```powershell
   powershell -ExecutionPolicy Bypass -File KasirATK\publish.ps1
   ```
   Untuk Windows 32-bit lama: tambahkan `-Arch x86`.
2. Salin folder `publish\KasirATK-x64` (isi: `KasirATK.exe`, ±150 MB; sengaja tidak dikompres agar cepat dibuka) ke PC toko lewat flashdisk,
   mis. ke `C:\KasirATK\`.
3. Jalankan `KasirATK.exe`. Tidak perlu memasang .NET atau apa pun: semuanya sudah ada di dalam exe.
4. Buat shortcut ke Desktop (klik kanan `KasirATK.exe` → *Send to* → *Desktop*).

Cek Windows 64/32-bit: *Settings → System → About → System type*.

## Kecepatan (diukur pada data uji 2 tahun: 51.100 nota, 3.000 barang, database 32 MB)
| Langkah | Waktu |
|---|---|
| Buka aplikasi → layar login | ±0,8 dtk |
| Dashboard pertama setelah login | ±90 ms |
| Dashboard dibuka ulang | ±45 ms |
| Scan barcode/SKU → masuk keranjang | ±10 ms |
| Simpan nota | ±50 ms |

Mengukur di PC toko: buat berkas kosong `perf.on` di `%LOCALAPPDATA%\KasirATK`, pakai aplikasi seperti biasa,
lalu lihat `perf.log` di folder yang sama. Hapus `perf.on` untuk mematikan.

## Data & backup
- Database: `%LOCALAPPDATA%\KasirATK\kasir_atk.db` (mode WAL, `synchronous=FULL`: tahan mati lampu).
- Backup otomatis ke `%LOCALAPPDATA%\KasirATK\Backup` saat aplikasi ditutup, saat tutup kas, sebelum migrasi,
  dan **saat aplikasi dibuka bila backup terakhir lebih dari 12 jam** (menangani mati lampu).
- Setiap backup didahului pemeriksaan keutuhan database. Bila database terdeteksi rusak, backup lama yang
  sehat tidak dihapus dan muncul peringatan.
- Retensi backup: 30 backup terbaru + 1 backup sehat per minggu (8 minggu) + 1 per bulan (12 bulan),
  baik di folder lokal maupun folder kedua.
- Atur folder backup kedua (flashdisk) di *Pengaturan → Backup*.

## Pengembangan
- .NET SDK 10, `dotnet build KasirATK\KasirATK.csproj`.
- Teknologi: WinForms, SQLite (Microsoft.Data.Sqlite + Dapper), ClosedXML.
- Data toko (`*.xlsx`, `*.db`) sengaja tidak diunggah ke GitHub (lihat `.gitignore`).
