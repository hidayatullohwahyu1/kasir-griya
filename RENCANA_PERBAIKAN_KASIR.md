# Rencana Perbaikan Aplikasi Kasir ATK (draf 1)

Status: draf Elephant, untuk ditinjau reviewer Goldfish (EGM).
Kode sumber: `KasirATK/` (C# WinForms, .NET 10, SQLite lewat Microsoft.Data.Sqlite + Dapper, ClosedXML).

## 1. Tujuan
Pemilik meminta aplikasi yang **ringan, cepat, modern, dan profesional**. Fitur bisnis (kasir, pesanan, piutang, stok, kas, laporan) sudah lengkap dan tidak diubah. Perbaikan hanya pada:
1. **Bisa dibangun ulang** (build) dengan andal.
2. **Kecepatan**: buka aplikasi, cari barang, dan dashboard terasa instan pada PC kasir kelas bawah.
3. **Tampilan modern & profesional** tanpa menambah pustaka UI pihak ketiga (tetap ringan).
4. **Keamanan data**: tidak boleh ada perubahan yang mengurangi ketahanan terhadap mati lampu.

Di luar cakupan: fitur baru (mis. layar HPP di `SPEK_LAYAR_HPP_TITIK_IMPAS.md`), ganti teknologi (WPF/web), ubah skema bisnis.

## 2. Temuan dari membaca kode
| # | Temuan | Dampak |
|---|---|---|
| T1 | Berkas proyek `KasirATK.csproj` **tidak ada**. Tanpa itu kode tidak bisa di-build. Sudah dibuat ulang (net10.0-windows, Dapper, Microsoft.Data.Sqlite, ClosedXML, `Data\Schema.sql` sebagai EmbeddedResource); build lulus. | Blocker |
| T2 | Paket `SQLitePCLRaw.lib.e_sqlite3 2.1.10` (dependensi Microsoft.Data.Sqlite) punya kerentanan tinggi (GHSA-2m69-gcr7-jv3q). | Keamanan |
| T3 | `Database.Open()` menjalankan `PRAGMA journal_mode = WAL` di **setiap** koneksi (58 pemanggil). `journal_mode=WAL` tersimpan permanen di berkas DB, jadi cukup sekali. | Lambat kecil per query |
| T4 | Tidak ada indeks untuk filter yang sering dipakai: `payments(paid_at)`, `payments(order_id)`, `expenses(expense_date)`, `sales(customer_id)`, `products(barcode)`, `products(sku)` sudah UNIQUE. Dashboard & kas memakai `paid_at`/`expense_date` tiap dibuka. | Lambat saat data bertahun-tahun |
| T5 | Cari barang di kasir (`ProductService.Search`) selalu `LIKE '%q%'` di nama/SKU/barcode (scan penuh) lalu baru mencari yang cocok persis. Pemindai barcode = kasus paling sering. | Lambat saat barang ribuan |
| T6 | Tidak ada konfigurasi rilis: start-up memakai JIT penuh. | Buka aplikasi lambat di PC lemah |
| T7 | Jendela tanpa border (FrmMain, FrmKasir) bersudut tajam di Windows 11; dialog lain memakai title bar bawaan. | Kurang modern |
| T8 | Font `Theme` dibuat sekali (baik), tetapi `UiKit.StyleGrid` membuat `new Font(...)` setiap dipanggil (dipanggil 2x per tabel, per form). Bocor handle GDI kecil. | Ringan |

## 3. Perubahan yang diusulkan

### P1. Build & dependensi (T1, T2)
- Pertahankan `KasirATK/KasirATK.csproj` yang dibuat ulang.
- Tambah referensi langsung `SQLitePCLRaw.bundle_e_sqlite3` versi terbaru yang sudah diperbaiki agar menimpa 2.1.10.
- Tambah `publish.ps1` (satu perintah) untuk membuat versi rilis di folder `publish/`.

### P2. Koneksi lebih ringan (T3)
- `Database.Open()` hanya menjalankan `PRAGMA synchronous = FULL; PRAGMA busy_timeout = 5000;` (keduanya berlaku per koneksi). `synchronous=FULL` **tetap** demi aman mati lampu.
- `journal_mode = WAL` dipasang sekali di awal `Migrator.Run()`.
- Connection pooling Microsoft.Data.Sqlite (aktif secara bawaan) tetap dipakai.

### P3. Indeks (T4) — migrasi versi 3
```sql
CREATE INDEX IF NOT EXISTS ix_payments_paid_at ON payments(paid_at);
CREATE INDEX IF NOT EXISTS ix_payments_order   ON payments(order_id);
CREATE INDEX IF NOT EXISTS ix_expenses_date    ON expenses(expense_date);
CREATE INDEX IF NOT EXISTS ix_sales_customer   ON sales(customer_id);
CREATE INDEX IF NOT EXISTS ix_products_barcode ON products(barcode);
```
Ditambahkan sebagai `(3, null, Migration3)` di `Migrator`. Migrator sudah membackup DB sebelum migrasi. Hanya menambah indeks; tidak mengubah data.

### P4. Cari barang jalur cepat (T5)
`ProductService.FindExact(code)`: `WHERE is_active = 1 AND (barcode = @q OR sku = @q COLLATE NOCASE) LIMIT 2`. `FrmKasir.SearchProduct()` memanggilnya dulu; bila tepat satu hasil, langsung masuk keranjang. Bila tidak, jatuh ke `Search()` lama (perilaku sekarang tidak berubah).

### P5. Start-up lebih cepat (T6)
Di `publish.ps1`: `dotnet publish -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=true`. ReadyToRun memangkas waktu JIT saat buka aplikasi. Tidak self-contained agar ukuran kecil (butuh .NET Desktop Runtime 10 terpasang).

### P6. Tampilan modern (T7, T8)
- `ThemedForm.OnHandleCreated`: minta sudut membulat Windows 11 (`DwmSetWindowAttribute`, atribut 33 = `DWMWA_WINDOW_CORNER_PREFERENCE`, nilai 2 = ROUND) untuk semua form. Di Windows 10 panggilan diabaikan (dibungkus try).
- Tombol: tambah warna hover yang konsisten (sudah ada) — tidak diubah.
- `UiKit.StyleGrid`: pakai font cache statis per ukuran (`Dictionary<float, Font>`) dan satu font header statis, bukan `new Font` tiap panggilan.

## 4. Risiko & cara uji
- **Migrasi v3** dijalankan pada DB yang sudah ada: hanya `CREATE INDEX IF NOT EXISTS`, aman dijalankan ulang; backup otomatis sebelum migrasi sudah ada.
- **WAL sekali**: bila DB lama belum WAL (mustahil, karena versi lama selalu memasang WAL), Migrator tetap memasangnya.
- **Uji**: `dotnet build` tanpa error; jalankan aplikasi pada DB kosong (folder `%LOCALAPPDATA%\KasirATK`) dan cek `PRAGMA user_version = 3`, `PRAGMA journal_mode = wal`, daftar indeks.

## 5. Implementation Plan
1. `KasirATK.csproj`: tambah `SQLitePCLRaw.bundle_e_sqlite3` (versi terbaru tanpa kerentanan).
2. `Data/Database.cs`: hapus `PRAGMA journal_mode = WAL;` dari `Open()`.
3. `Data/Migrator.cs`: di awal `Run()` jalankan `PRAGMA journal_mode = WAL;`; tambah konstanta `Migration3` (SQL P3) dan entri `(3, null, Migration3)`.
4. `Services/ProductService.cs`: tambah `FindExact(string code)` sesuai P4.
5. `Forms/FrmKasir.cs` `SearchProduct()`: panggil `FindExact` dulu.
6. `Forms/ThemedForm.cs`: sudut membulat (P6).
7. `UI/UiKit.cs`: cache font di `StyleGrid`.
8. Tambah `KasirATK/publish.ps1`.
9. Build, jalankan, verifikasi sesuai Bagian 4.
