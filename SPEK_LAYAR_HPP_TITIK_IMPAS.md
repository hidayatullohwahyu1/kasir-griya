# Spesifikasi: Layar "HPP & Titik Impas" (draf 2, sudah ditinjau 3 peninjau EGM)

Status: **menunggu persetujuan Pemilik**. Belum ada kode.
Bagian 1-6 untuk Pemilik (bahasa awam). Bagian A (lampiran) untuk pembuat kode.

---

## 1. Tujuan
Menjawab tiga pertanyaan tanpa kalkulator, untuk **satu jenis jasa** (mis. "Fotokopi A4"):
1. Berapa biaya tetap per bulan yang harus ditutup?
2. Berapa **biaya penuh per lembar** (bahan + bagian biaya tetap)?
3. Berapa lembar per bulan agar **impas** (untung = 0), berapa **harga impas**, dan berapa **harga saran** agar untung?

Layar ini hanya alat hitung dan saran. Ia **tidak mengubah** harga jual, tarif, atau nota lama. Satu-satunya perubahan data adalah tombol opsional "Pakai sebagai biaya per unit" (lihat 4.5), yang hanya berlaku untuk **nota baru**.

**Cakupan:** angka impas dihitung seolah-olah *jasa yang dipilih* menanggung semua biaya tetap. Untung dari jual ATK bisa mengurangi beban itu lewat kolom "Kontribusi laba ATK" (4.3). Karena itu angka di sini boleh berbeda dari laba bersih di menu Laporan.

## 2. Istilah (penjelasan awam)
- **Biaya tetap:** biaya yang tetap ada walau tidak ada pembeli: sewa, listrik, gaji, perawatan mesin.
- **Biaya bahan per lembar:** biaya yang bertambah tiap lembar: kertas + toner. Diisi di menu Jasa ("Estimasi biaya per unit").
- **HPP penuh per lembar** = biaya bahan + bagian biaya tetap per lembar.
- **Harga impas:** harga terendah agar tidak rugi (untung = 0).
- **Harga saran:** harga impas ditambah **markup** (tambahan persen di atas biaya, mis. 20%), dibulatkan naik ke kelipatan Rp 50.
- **Titik impas:** jumlah lembar per bulan agar total untung dari lembar itu sama dengan biaya tetap.
- **Tarif bertingkat, mode ALL:** seluruh lembar memakai harga tingkat tertinggi yang tercapai (150 lembar semua Rp 200).
- **Tarif bertingkat, mode MARGINAL:** tiap bagian jumlah memakai harganya sendiri (10 lembar Rp 300, 90 lembar Rp 250, 50 lembar Rp 200).

## 3. Siapa yang boleh memakai
Hanya **Pemilik**. Menu "HPP & Impas" muncul di sidebar bagian Pemilik. Kasir tidak melihatnya, dan layarnya sendiri menolak dibuka bila yang masuk bukan Pemilik.

## 4. Isian di layar (semua rupiah bulat; mesin menghitung dengan desimal)

### 4.1 Jasa yang dihitung
Daftar pilihan varian jasa aktif. Menampilkan biaya bahan per unit sekarang (`unit_cost`) sebagai nilai awal, boleh diubah **hanya untuk simulasi** (boleh pecahan, mis. 37,5).

### 4.2 Biaya tetap bulanan
Tabel baris: nama + jumlah per bulan. Baris bawaan: **Sewa, Listrik, Gaji karyawan, Perawatan mesin, Lain-lain** (awal: 0). Maksimal 50 baris; tiap jumlah 0 sampai Rp 10 miliar.
- Tombol **"Isi dari pengeluaran"** mengisi baris bawaan dari menu Pengeluaran: Sewa, Listrik, Gaji / upah, Perawatan mesin langsung; **Transportasi, Konsumsi, Lain-lain digabung ke baris "Lain-lain"**. **"Toner / tinta" sengaja tidak dihitung** karena sudah termasuk biaya bahan per lembar (agar tidak dihitung dua kali). Kategori "Pembelian stok", "Tambah kas", "Ambil kas pemilik" bukan biaya dan dilewati.
- **Rentang data:** *N bulan kalender penuh sebelum bulan berjalan* (pilihan N = 1, 3, 6; awal 3). Pembagi = jumlah bulan yang benar-benar punya data dalam rentang itu (bukan selalu N). Layar menampilkan "berdasarkan X bulan data". Bila tidak ada data: pesan "Belum ada data pengeluaran".
- Hasilnya boleh diedit tangan. Baris boleh ditambah/dihapus; nama tidak boleh kosong.

### 4.3 Biaya tetap lain
- **Upah Pemilik per bulan** (awal 0). Bila Pemilik juga mencatat gajinya sendiri di "Gaji / upah", jangan isi di sini, agar tidak dobel.
- **Kontribusi laba ATK per bulan** (awal 0): perkiraan laba kotor dari jual ATK yang ikut menutup biaya tetap. Tombol **"Isi dari penjualan"** menghitung laba kotor ATK (rentang & pembagi sama seperti 4.2).
- **Biaya tetap bersih** `F` = (jumlah 4.2) + upah Pemilik − kontribusi ATK, minimal 0.

### 4.4 Volume dan harga
- **Perkiraan jumlah per bulan (V)** untuk **jasa yang dipilih saja** (bilangan bulat > 0, maksimal 100 juta). Tombol **"Isi dari penjualan"**: jumlah terjual varian itu pada nota SELESAI di rentang 4.2, dibagi jumlah bulan data, dibulatkan ke terdekat.
- **Markup target (%)**: 0 sampai 200, awal 20.
- **Harga jual yang dipakai (p):** pilihan
  - *Rata-rata harga nyata* (awal bila ada penjualan): total uang jasa itu ÷ total lembar, rentang 4.2.
  - *Harga tarif untuk jumlah n*: n isian sendiri (awal 10), memakai mode ALL/MARGINAL yang aktif.
  Bila tidak ada penjualan, pilihan awal otomatis "harga tarif n".

### 4.5 Tombol "Pakai sebagai biaya per unit" (opsional)
Menulis **hanya biaya bahan** (angka 4.1, dibulatkan ke rupiah) ke `Jasa → Estimasi biaya per unit`. Tidak pernah menulis HPP penuh. Muncul konfirmasi: *"Ini mengubah biaya bahan dan hanya berlaku untuk NOTA BARU. Nota lama tidak berubah. Lanjutkan?"*

### 4.6 Penyimpanan isian
Isian disimpan saat layar ditutup dan saat menekan **"Simpan asumsi"**. Bila data tersimpan rusak/tidak terbaca, layar memakai nilai awal tanpa pesan error.

## 5. Rumus (dihitung dengan desimal; dibulatkan hanya saat ditampilkan)
Notasi: `F` biaya tetap bersih, `V` volume, `c` biaya bahan per lembar, `p` harga jual, `k` = markup%.

1. Biaya tetap per lembar `f = F / V` (tampil dibulatkan **naik** ke rupiah).
2. HPP penuh `H = c + f`.
3. **Harga impas** `= H` (tampil dibulatkan naik ke rupiah).
4. **Harga saran** `= ceil( H × (100 + k) / 100 / 50 ) × 50` (kelipatan 50 ke atas; bila pas kelipatan 50, tidak naik).
5. **Titik impas (jumlah)** `Q = ceil( F / (p − c) )` bila `p > c`. Bila `p ≤ c`: "Harga di bawah biaya bahan, tidak akan pernah impas." (periksa ini **lebih dulu**). Bila `F = 0`: `Q = 0`, "Tidak ada biaya tetap".
6. **Titik impas (omzet)** `= Q × p`.
7. **Untung bersih perkiraan** pada volume V: `(p − c) × V − F`.
8. **Status** pembanding `p` terhadap `H`: UNTUNG bila `p > H + 1`, IMPAS bila `|p − H| ≤ 1`, RUGI bila `p < H − 1`.

## 6. Tampilan
- **Kartu ringkasan:** Biaya tetap bersih/bulan; Biaya tetap per lembar; HPP penuh per lembar; **Harga impas**; **Harga saran**; Titik impas (jumlah); Titik impas (omzet); Untung bersih perkiraan.
- **Tabel simulasi** untuk n = 1, 10, 50, 100, 500: harga satuan tarif (mode aktif), untung per lembar sebelum biaya tetap (`harga − c`), **titik impas bila harga itu dipakai**, status terhadap `H`.
- Kartu yang bergantung pada V menampilkan "-" bila V kosong (f, H, impas harga, saran, untung). Titik impas tidak bergantung pada V.
- Isian salah (negatif/bukan angka/melewati batas) ditandai merah dan hitungan berhenti sampai diperbaiki.
- Teks bantuan awam di bawah tiap kartu. Terbaca di tema terang dan gelap.

---

## A. Lampiran teknis (untuk pembuat kode)

**A.1 Data.** Tidak ada tabel baru, tidak ada migrasi. Kunci baru di `settings` (nilai awal bila belum ada): `fixed_costs_json` ( `[{"name":"Sewa","amount":0},...]`, awal 5 baris bawaan), `owner_wage`=0, `atk_contribution`=0, `monthly_volume`=kosong, `markup_pct`=20, `history_months`=3, `impas_variant_id`=kosong, `impas_price_mode`="REAL" atau "TIER", `impas_example_n`=10. JSON dibaca dengan `System.Text.Json` ke `record FixedCost(string Name, long Amount)`; gagal baca → nilai awal.

**A.2 Berkas.** Baru: `Services/BreakEvenService.cs` (murni, tanpa database), `Forms/FrmImpas.cs` (turunan `ThemedForm`, Esc menutup). Ubah: `Forms/FrmMain.cs` (satu `Item(...)` bagian Pemilik di bawah Laporan; ikon dari `Theme.Icons`, tambah konstanta bila perlu). Tidak mengubah `SalesService`, `PricingService`, `ReportService`, skema.

**A.3 Layanan murni.**
```
record BreakEvenInput(decimal FixedCostNet, long Volume, decimal VarCost, decimal Price, int MarkupPct);
record BreakEvenResult(decimal? FixedPerUnit, decimal? FullCost, decimal? SuggestedPrice,
                       long? BreakEvenQty, decimal? BreakEvenRevenue, decimal? ProfitAtVolume,
                       BreakEvenIssue Issue);  // None, NoVolume, PriceBelowCost, NoFixedCost
static BreakEvenResult Calculate(BreakEvenInput i);
```
`decimal` dipakai di semua operasi; tidak ada `long × long` tanpa `checked`.

**A.4 Pengambilan data.** Rentang: bulan kalender penuh sebelum bulan berjalan, mundur N bulan, memakai `Day.Start/End`. Pengeluaran: `expenses` dengan `ExpenseService.IsOperating(category)` dan `amount > 0`, dijumlah per kategori. Volume & harga nyata: `sale_items` join `sales` (`status='SELESAI'`), `variant_id` terpilih, `item_type='SERVICE'`. Laba ATK: `line_total − unit_cost×quantity` untuk `item_type='PRODUCT'`. Jumlah bulan data = jumlah bulan kalender berbeda dalam rentang yang punya baris; bila 0, pesan "Belum ada data".
`PricingService.Calculate` melempar `InvalidOperationException` bila varian tanpa tarif: periksa daftar tarif kosong lebih dulu dan tampilkan "Jasa ini belum punya tarif".

**A.5 Keamanan.** Konstruktor `FrmImpas` dan tombol 4.5 memeriksa `AuthService` bahwa pengguna adalah Pemilik.

**A.6 Pengujian** (fungsi murni; tanpa Visual Studio bisa dicek tangan). Dasar: c=150, markup 20, tarif 1-10=300, 11-100=250, 101+=200.

| Kasus | Masukan | Hasil yang benar |
|---|---|---|
| Dasar | F=2.500.000, V=10.000, p=300 | f=250; H=400; saran 500; Q=16.667; omzet 5.000.100; untung −1.000.000 |
| Kontribusi ATK | F bersih=2.000.000 (2.500.000−500.000), V=10.000, p=300 | f=200; H=350; saran 450; Q=13.334; untung −500.000 |
| V kosong | F=2.500.000, p=300 | f,H,saran,untung = "-"; Q=16.667 |
| F=0 | V=10.000 | f=0; H=150; Q=0 "Tidak ada biaya tetap" |
| p ≤ c | p=150 | "tidak akan pernah impas" |
| p = c+1 | p=151, F=2.500.000 | Q=2.500.000 |
| Pas dibagi | F=300.000, p=300 | Q=2.000 (tanpa pembulatan naik) |
| Harga lain | F=2.500.000, p=250 / p=200 | Q=25.000 / Q=50.000 |
| Tarif n, ALL | n=1,10,50,100,500 | 300,300,250,250,200 |
| Tarif n, MARGINAL | n=50 / n=500 | 260 / 211 |
| Batas | jumlah negatif atau > Rp 10 miliar; V > 100 juta | ditolak (merah) |

**A.7 Di luar cakupan.** Mengubah harga otomatis, riwayat skenario, grafik, ekspor Excel layar ini, biaya tetap per barang ATK.
