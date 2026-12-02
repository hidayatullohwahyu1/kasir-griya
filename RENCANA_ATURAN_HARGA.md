# Rancangan: Kasir ATK mengikuti "Aturan Harga Griya Copy"

Status: dikerjakan (Desember 2026). Acuan harga: `Aturan Harga Griya Copy.md`.

## 1. Yang belum bisa dilakukan aplikasi lama
| Aturan | Masalah di aplikasi lama |
|---|---|
| Paket 3 lembar Rp1.000 (1 sisi, di bawah 100 lembar) | Tarif hanya "harga per lembar mulai jumlah X". |
| Jumlah lembar = halaman × rangkap; 2 sisi: 2 halaman = 1 lembar | Kasir harus menghitung lembar sendiri. |
| 2 sisi halaman ganjil: lembar terakhir harga 1 sisi | Tidak ada. |
| Partai dihitung dari **total lembar satu pesanan** (1 sisi + 2 sisi) | Partai dihitung per baris. |
| Jilid: harga dipilih otomatis dari tebal dokumen | Tarif hanya menurut jumlah buku. |
| Menu **Lainnya** (nama, harga, jumlah) untuk semua kasir | Item manual (F10) hanya untuk Pemilik, tanpa jumlah. |
| Menu **Atur Harga** | Bernama "Jasa & Tarif". |

## 2. Perubahan data (migrasi versi 5, hanya menambah kolom)
Kolom baru di `service_variants`:

| Kolom | Arti | Contoh |
|---|---|---|
| `input_mode` | Cara kasir mengisi jumlah: `QTY` (jumlah langsung), `PAGES` (halaman × rangkap), `THICKNESS` (tebal dokumen + jumlah buku) | Fotokopi = PAGES, Jilid = THICKNESS |
| `price_group` | Kelompok harga partai: tingkat tarif dipilih dari **total** jumlah semua baris satu nota dengan kelompok sama | `FOTOKOPI` |
| `pack_qty`, `pack_price` | Paket: tiap `pack_qty` satuan berharga `pack_price`, hanya selama belum mencapai harga partai | 3 lembar = Rp1.000 |
| `odd_variant_id` | Untuk varian 2 sisi: halaman ganjil terakhir dihitung sebagai varian ini | Fotokopi 2 sisi → Fotokopi 1 sisi |
| `max_size` | Untuk `THICKNESS`: tebal maksimal (lembar). Lebih tebal → pakai Lainnya | Lakban 150, spiral 100 |
| `sort_order` | Urutan tombol di kasir | |

Untuk `THICKNESS`, tabel tarif dibaca sebagai "mulai tebal X lembar → harga per buku".
Tabel nota (`sale_items`) tidak berubah: nama baris memuat rincian, mis. "Jilid lakban (60 lbr)",
"Fotokopi 1 sisi (3 paket + 1 lbr)".

## 3. Hitungan harga (satu tempat: `PricingService.PriceCart`)
Untuk tiap baris jasa (bukan item manual, bukan harga yang diubah Pemilik):
1. Jumlah acuan tingkat = total jumlah semua baris dengan `price_group` sama (atau jumlah baris itu sendiri bila tanpa kelompok).
2. Harga per satuan = tarif tingkat tertinggi yang tercapai oleh jumlah acuan (aturan ALL, sesuai daftar harga).
   Tanpa kelompok, pengaturan ALL/MARGINAL lama tetap berlaku.
3. Bila varian punya paket dan tingkat yang tercapai masih tingkat pertama:
   total = (jumlah div paket) × harga paket + sisa × harga satuan (dipakai bila lebih murah).
4. `THICKNESS`: harga per buku = tarif menurut tebal; total = jumlah buku × harga.

Harga dihitung ulang untuk **seluruh keranjang** setiap kali ada perubahan, sehingga menambah baris 2 sisi
bisa membuat baris 1 sisi ikut turun ke harga partai.

## 4. Layar kasir
- Klik tombol Fotokopi/Print → kotak **Halaman** dan **Rangkap** (Enter, Enter). Tampil rincian:
  "7 halaman × 1 rangkap = 3 lembar 2 sisi + 1 lembar 1 sisi". Sisa ganjil masuk ke baris 1 sisi.
- Klik tombol Jilid → kotak **Tebal (lembar)** dan **Jumlah buku**. Terlalu tebal → diarahkan ke Lainnya.
- Tombol **Lainnya** (F10) untuk semua pengguna: nama, harga satuan, jumlah.
- Jumlah di keranjang tetap bisa diubah (dalam lembar / buku); harga ikut dihitung ulang.
- Tombol cepat dibuat lebih ringkas agar 13 tombol muat.

## 5. Menu Atur Harga (dulu "Jasa & Tarif")
- Form varian mendapat isian: cara isi jumlah, kelompok partai, paket, varian sisa ganjil, tebal maksimal, urutan.
- Tombol **Pasang tarif Griya Copy**: membuat/memperbarui semua varian sesuai daftar harga, menonaktifkan
  varian lama lain (setelah konfirmasi), dan memasang aturan ALL.

## 6. Yang tidak berubah
Nota lama, laporan, stok, pesanan, piutang. Tidak ada data yang dihapus. Database dibackup otomatis sebelum migrasi.
