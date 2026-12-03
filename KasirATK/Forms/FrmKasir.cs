using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;
using KasirATK.UI;

namespace KasirATK.Forms;

/// <summary>
/// Layar kasir. F2 cari barang | F3 pilih jasa | F4 pelanggan | F5 ganti satuan | F6 ubah harga (Pemilik) |
/// F7 ubah jumlah | F8 diskon | F9 bayar | F10 Lainnya (nama, harga, jumlah) | Del hapus baris | Esc batal.
/// Mode pesanan: FrmKasir(order) = pengambilan pesanan; DP yang sudah masuk dipotong dari tagihan.
/// Alur fotokopi: klik tombol cepat -> ketik halaman -> Enter -> rangkap -> Enter -> F9 -> ketik uang -> Enter.
/// Harga jasa dihitung ulang untuk seluruh keranjang (PricingService.PriceCart): paket, harga partai per nota, jilid menurut tebal.
/// </summary>
public class FrmKasir : ThemedForm
{
    protected override bool Frameless => true;
    protected override bool ShowMinimize => false;

    private readonly BindingList<CartLine> _lines = new();
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        EditMode = DataGridViewEditMode.EditProgrammatically, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false, ScrollBars = ScrollBars.Vertical, AllowUserToResizeRows = false
    };
    private readonly Label _lblCount = new() { Dock = DockStyle.Fill, AutoSize = false, ForeColor = Theme.TextMuted, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.Small, UseMnemonic = false, Tag = "ui" };
    private readonly TextBox _txtSearch = new()
    {
        Dock = DockStyle.Fill, Font = new Font(Theme.FontName, 14), BorderStyle = BorderStyle.None, BackColor = Theme.Card, ForeColor = Theme.Text,
        PlaceholderText = "Ketik nama / kode / barcode lalu Enter", Tag = "ui"
    };
    private readonly FlowLayoutPanel _quick = new() { Dock = DockStyle.Top, Height = 60, AutoScroll = true, WrapContents = true, Padding = new Padding(0), BackColor = Theme.Bg, Tag = "ui" };
    private readonly Label _lblEmpty = new()
    {
        Dock = DockStyle.Fill, BackColor = Color.Transparent, ForeColor = Theme.TextMuted, TextAlign = ContentAlignment.MiddleCenter,
        Font = new Font(Theme.FontName, 12), UseMnemonic = false, Tag = "ui",
        Text = "Keranjang masih kosong\n\nKlik tombol jasa di atas, atau ketik nama barang lalu Enter"
    };
    private readonly Label _lblSubtotal = Value(Theme.Text);
    private readonly Label _lblDiscount = Value(Theme.Text);
    private readonly Label _lblDp = Value(Theme.Warn);
    private readonly Label _lblDue = Value(Theme.AccentDark, true);
    private readonly Label _lblTotal = new()
    {
        AutoSize = false, Width = 340, Height = 62, Font = Theme.Total, ForeColor = Theme.Text, TextAlign = ContentAlignment.MiddleLeft,
        UseMnemonic = false, Tag = "ui"
    };
    private readonly Label _lblCustomer = new()
    {
        AutoSize = false, Width = 340, Height = 36, Font = Theme.BodyBold, ForeColor = Theme.Text, BackColor = Theme.Bg,
        TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0), UseMnemonic = false, Tag = "ui"
    };
    private readonly Label _lblBanner = new()
    {
        Dock = DockStyle.Top, Height = 40, Font = Theme.BodyBold, BackColor = Theme.WarnSoft, ForeColor = Theme.WarnInk,
        TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14, 0, 0, 0), Visible = false, UseMnemonic = false, Tag = "ui"
    };
    private readonly Label _lblChange = new()
    {
        AutoSize = false, Width = 340, Height = 76, Font = new Font(Theme.FontName, 18, FontStyle.Bold), ForeColor = Theme.AccentDark,
        TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false, Tag = "ui", BackColor = Theme.Card
    };
    private readonly Label _lblHint = new()
    {
        AutoSize = false, Width = 340, Height = 48, ForeColor = Theme.TextMuted, Font = Theme.Small, UseMnemonic = false, Tag = "ui"
    };
    private readonly Button _btnPay = UiKit.MakeButton("BAYAR  (F9)", BtnKind.Primary, 64, new Font(Theme.FontName, 15f, FontStyle.Bold));
    private readonly Button _btnCancel = UiKit.MakeButton("Batal", BtnKind.Danger, 40);
    private readonly Button _btnPrint = UiKit.MakeButton("Cetak  F11", BtnKind.Secondary, 40);
    private readonly Button _btnQty = UiKit.MakeButton("Jumlah  F7", BtnKind.Secondary, 36, Theme.Body);
    private readonly Button _btnDisc = UiKit.MakeButton("Diskon  F8", BtnKind.Secondary, 36, Theme.Body);
    private readonly Button _btnDel = UiKit.MakeButton("Hapus baris", BtnKind.Secondary, 36, Theme.Body);
    private readonly Button _btnNote = UiKit.MakeButton("Keterangan F12", BtnKind.Secondary, 40);

    private static Label Value(Color color, bool bold = false) => new()
    {
        AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, ForeColor = color,
        Font = bold ? Theme.H2 : new Font(Theme.FontName, 11), UseMnemonic = false, Tag = "ui"
    };

    private long _discount;
    private TierMode _mode;
    private readonly OrderRow? _order;
    private Customer? _customer;
    private long _lastSaleId;               // nota terakhir yang tersimpan (untuk cetak ulang F11)
    private long _dp;                       // DP pesanan yang sudah masuk (0 jika bukan mode pesanan)
    private readonly bool _isOwner = AuthService.CurrentUser?.IsOwner == true;

    public FrmKasir(OrderRow? order = null)
    {
        _order = order;
        Text = "Kasir";
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1000, 600);
        KeyPreview = true;

        // ---- tabel keranjang
        AddCol("Barang / jasa", "ItemName", 300, false, true);
        AddCol("Jumlah", "Quantity", 100, true, false, "N0", true);
        AddCol("Satuan", "UnitName", 100, false);
        AddCol("Harga", "UnitPrice", 120, false, false, "N0", true);
        AddCol("Subtotal", "LineTotal", 140, false, false, "N0", true);
        _grid.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        UiKit.StyleGrid(_grid, 46, 12f);
        _grid.DataSource = _lines;
        _grid.Controls.Add(_lblEmpty);

        // ---- kolom kiri: banner, pencarian, tombol jasa, keranjang
        var left = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(16, 16, 8, 16), Tag = "ui" };
        var cart = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(1) };
        cart.Controls.Add(_grid);

        // Bilah di bawah keranjang: jumlah baris + tombol naik/turun (berguna bila item banyak).
        var cartBar = new Panel { Dock = DockStyle.Bottom, Height = 42, BackColor = Theme.Card, Padding = new Padding(14, 4, 6, 4), Tag = "ui" };
        var btnUp = UiKit.MakeButton("▲ Naik", BtnKind.Secondary, 34, Theme.SmallBold);
        var btnDown = UiKit.MakeButton("▼ Turun", BtnKind.Secondary, 34, Theme.SmallBold);
        btnUp.Dock = btnDown.Dock = DockStyle.Right;
        btnUp.Width = btnDown.Width = 84;
        btnUp.Click += (_, _) => ScrollCart(-1);
        btnDown.Click += (_, _) => ScrollCart(1);
        cartBar.Controls.Add(_lblCount);
        cartBar.Controls.Add(btnUp);
        cartBar.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 6, Tag = "ui" });
        cartBar.Controls.Add(btnDown);
        cartBar.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 6, Tag = "ui" });
        cart.Controls.Add(cartBar);
        _grid.BringToFront();

        var search = new CardPanel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(16, 11, 12, 8) };
        search.Controls.Add(_txtSearch);                                     // Fill: ditambahkan dulu
        search.Controls.Add(new Label { Text = Theme.Icons.Search, Dock = DockStyle.Left, Width = 34, Font = new Font(Theme.IconFontName, 13f), ForeColor = Theme.TextMuted, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, Tag = "ui" });
        search.Controls.Add(new Label { Text = "F2", Dock = DockStyle.Right, Width = 34, Font = Theme.SmallBold, ForeColor = Theme.TextMuted, TextAlign = ContentAlignment.MiddleRight, UseMnemonic = false, Tag = "ui" });

        left.Controls.Add(cart);
        left.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Theme.Bg, Tag = "ui" });
        left.Controls.Add(_quick);
        left.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Theme.Bg, Tag = "ui" });
        left.Controls.Add(search);
        left.Controls.Add(_lblBanner);

        // ---- kolom kanan: ringkasan
        var rightWrap = new Panel { Dock = DockStyle.Right, Width = 404, BackColor = Theme.Bg, Padding = new Padding(8, 16, 16, 16), Tag = "ui" };
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 18, 20, 14) };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Card, AutoScroll = false, Tag = "ui" };
        flow.Controls.Add(new Label { Text = "RINGKASAN", AutoSize = true, Font = Theme.SmallBold, ForeColor = Theme.TextMuted, UseMnemonic = false, Tag = "ui" });
        flow.Controls.Add(_lblCustomer);
        _lblCustomer.Margin = new Padding(3, 8, 3, 6);
        flow.Controls.Add(Row("Subtotal", _lblSubtotal));
        flow.Controls.Add(Row("Diskon", _lblDiscount));
        flow.Controls.Add(Line());
        flow.Controls.Add(new Label { Text = "TOTAL", AutoSize = true, Font = Theme.SmallBold, ForeColor = Theme.TextMuted, Margin = new Padding(3, 6, 3, 0), UseMnemonic = false, Tag = "ui" });
        flow.Controls.Add(_lblTotal);
        var rowDp = Row("DP masuk", _lblDp);
        var rowDue = Row("Sisa bayar", _lblDue);
        rowDp.Visible = rowDue.Visible = order != null;
        flow.Controls.Add(rowDp);
        flow.Controls.Add(rowDue);
        flow.Controls.Add(_btnPay);
        _btnPay.Width = 340; _btnPay.Margin = new Padding(3, 12, 3, 8);

        var small = new FlowLayoutPanel { Width = 340, Height = 42, WrapContents = false, BackColor = Theme.Card, Margin = new Padding(0), Tag = "ui" };
        foreach (var b in new[] { _btnQty, _btnDisc, _btnDel }) { b.Width = 106; b.Margin = new Padding(3, 3, 3, 3); small.Controls.Add(b); }
        flow.Controls.Add(small);

        var big = new FlowLayoutPanel { Width = 340, Height = 48, WrapContents = false, BackColor = Theme.Card, Margin = new Padding(0), Tag = "ui" };
        _btnCancel.Width = 80; _btnNote.Width = 124; _btnPrint.Width = 118;
        _btnNote.Font = _btnPrint.Font = Theme.BodyBold;
        foreach (var b in new[] { _btnCancel, _btnNote, _btnPrint }) { b.Margin = new Padding(3, 3, 3, 3); big.Controls.Add(b); }
        flow.Controls.Add(big);

        flow.Controls.Add(_lblChange);
        flow.Controls.Add(_lblHint);
        flow.Controls.Add(_lblKeys = new Label
        {
            AutoSize = false, Width = 340, Height = 100, ForeColor = Theme.TextMuted, Font = Theme.Small, UseMnemonic = false, Tag = "ui",
            Text = "F2 cari  •  F3 pilih jasa  •  F4 pelanggan\nF5 satuan  •  F6 ubah harga (Pemilik)\nF7 / klik sel kuning = ubah jumlah\nF8 diskon  •  F9 bayar  •  F10 Lainnya\nF11 cetak nota  •  F12 keterangan baris\nDel hapus baris  •  Esc kosongkan / tutup"
        });
        card.Controls.Add(flow);
        // Layar pendek (1366x768, mode pesanan, skala 125%): daftar tombol pintas disembunyikan bila tidak muat,
        // supaya tombol BAYAR, kembalian, dan pesan tetap terlihat utuh.
        flow.Resize += (_, _) => FitSummary(flow);
        flow.Layout += (_, _) => FitSummary(flow);
        rightWrap.Controls.Add(card);

        Controls.Add(left);
        Controls.Add(rightWrap);
        left.BringToFront();

        _mode = SettingsService.GetTierMode();
        LoadQuickButtons();
        SetupOrderMode();
        UpdateTotals();

        _txtSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { SearchProduct(); e.Handled = true; e.SuppressKeyPress = true; }
        };
        _btnPay.Click += (_, _) => Pay();
        _btnQty.Click += (_, _) => { if (Selected != null) BeginQtyEdit(Selected); else SetHint("Pilih baris di keranjang dulu."); };
        _lblCustomer.Cursor = Cursors.Hand;
        _lblCustomer.Click += (_, _) => PickCustomer();
        _grid.CellClick += (_, e) =>
        {
            // klik sel kuning "Jumlah" atau klik ganda baris mana pun = ubah jumlah
            if (e.RowIndex >= 0 && e.RowIndex < _lines.Count && _grid.Columns[e.ColumnIndex].Name == "Quantity") BeginQtyEdit(_lines[e.RowIndex]);
        };
        _grid.SelectionChanged += (_, _) => UpdateCartCount();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.RowIndex < _lines.Count) BeginQtyEdit(_lines[e.RowIndex]); };
        _btnDisc.Click += (_, _) => SetDiscount();
        _btnDel.Click += (_, _) => DeleteLine();
        _btnPrint.Click += (_, _) => ShowLastReceipt();
        _btnNote.Click += (_, _) => EditNote();
        _btnCancel.Click += (_, _) => ClearCart();
        _grid.CellEndEdit += (_, e) => OnQtyEdited(e.RowIndex);
        SetupCartMenu();
        _grid.DataError += (_, e) => { e.ThrowException = false; _grid.CancelEdit(); SetHint("Jumlah harus berupa angka."); };
        KeyDown += OnFormKeyDown;
        FormClosed += (_, _) => _flash.Dispose();
        FormClosing += (_, e) =>
        {
            if (_lines.Count > 0 && DialogResult != DialogResult.OK &&
                !Dialog.Confirm(this, "Kasir", "Keranjang belum dibayar. Tutup dan buang isinya?", "Buang & tutup", "Kembali", DialogKind.Danger))
                e.Cancel = true;
        };
        Shown += (_, _) =>
        {
            _txtSearch.Focus();
            Helpers.Perf.Mark("kasir tampil");
            if (CashService.GetOpenShift() == null)
                SetHint("PERINGATAN: kas belum dibuka. Buka di menu Kas harian agar uang tunai tercatat di laporan kas.");
        };
    }

    private Label? _lblKeys;
    private bool _fitting;

    private void FitSummary(FlowLayoutPanel flow)
    {
        if (_fitting || _lblKeys == null) return;
        _fitting = true;
        try
        {
            // Posisi nyata hasil tata letak: bawah kontrol terakhir (selain daftar pintas) + tinggi daftar pintas.
            int bottom = 0;
            foreach (Control c in flow.Controls)
                if (c.Visible && c != _lblKeys) bottom = Math.Max(bottom, c.Bottom + c.Margin.Bottom);
            bool show = bottom + _lblKeys.Margin.Vertical + _lblKeys.Height <= flow.ClientSize.Height;
            if (_lblKeys.Visible != show) _lblKeys.Visible = show;
        }
        finally { _fitting = false; }
    }

    private static Control Row(string label, Label value)
    {
        var t = new TableLayoutPanel { Width = 340, Height = 30, ColumnCount = 2, RowCount = 1, BackColor = Theme.Card, Margin = new Padding(0), Tag = "ui" };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        t.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.TextMuted, Font = Theme.Body, UseMnemonic = false, Tag = "ui" }, 0, 0);
        t.Controls.Add(value, 1, 0);
        return t;
    }

    private static Control Line() => new Panel { Width = 340, Height = 1, BackColor = Theme.Border, Margin = new Padding(0, 8, 0, 4), Tag = "ui" };

    private void ClearCart()
    {
        if (_lines.Count == 0) { SetHint("Keranjang sudah kosong."); return; }
        if (!ConfirmClear()) return;
        _lines.Clear(); _discount = 0; _lastNote = ""; UpdateTotals();
        _txtSearch.Focus();
    }

    /// <summary>Kosongkan keranjang: Enter TIDAK menghapus (aman dari Enter pemindai); tekan Y untuk ya.</summary>
    private bool ConfirmClear() =>
        Dialog.Confirm(this, "Kasir", $"Kosongkan keranjang ({_lines.Count} baris)?", "Kosongkan", "Kembali", DialogKind.Danger);

    private void AddCol(string header, string prop, int width, bool editable, bool fill = false, string? format = null, bool right = false)
    {
        var col = new DataGridViewTextBoxColumn
        {
            HeaderText = header, DataPropertyName = prop, Width = width, ReadOnly = !editable, Name = prop
        };
        if (format != null) col.DefaultCellStyle.Format = format;
        if (right) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        if (editable) col.DefaultCellStyle.BackColor = Theme.Editable;
        _grid.Columns.Add(col);
    }

    // ------------------------------------------------------------------ pelanggan & pesanan

    private void SetupOrderMode()
    {
        if (_order == null) { ShowCustomer(); return; }

        _customer = new Customer { Id = _order.CustomerId ?? 0, Name = _order.CustomerName, Phone = _order.Phone };
        _dp = _order.DpPaid;
        _lblBanner.Visible = true;
        _lblBanner.Text = $"  AMBIL PESANAN {_order.OrderNo}  -  {_order.CustomerName}  -  DP masuk {CurrencyHelper.Format(_dp)}";
        Text = "Kasir - ambil pesanan " + _order.OrderNo;
        if (_order.EstimateTotal > 0)
        {
            _lines.Add(new CartLine
            {
                ItemType = "SERVICE", IsManual = true, ItemName = _order.Description, UnitName = "pesanan",
                Quantity = 1, UnitPrice = _order.EstimateTotal, LineTotal = _order.EstimateTotal
            });
        }
        ShowCustomer();
        SetHint("Periksa harga akhir (F6 ubah harga, Pemilik) atau tambah item, lalu F9.");
    }

    private void ShowCustomer()
    {
        _lblCustomer.Text = _customer == null
            ? "Pelanggan: umum  (klik / F4 untuk pilih)"
            : "Pelanggan: " + _customer.Name;
    }

    private void PickCustomer()
    {
        if (_order != null) { SetHint("Pelanggan pesanan tidak dapat diganti."); return; }
        var items = new List<(string, object)> { ("(Umum / tanpa pelanggan)", 0L), ("+ Pelanggan baru ...", -1L) };
        items.AddRange(CustomerService.ListActive().Select(c =>
            ((string)(c.Name + (string.IsNullOrWhiteSpace(c.Phone) ? "" : "   " + c.Phone)), (object)c)));
        using var dlg = new FrmPilihItem("Pilih pelanggan", items);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        switch (dlg.SelectedTag)
        {
            case long id when id == 0:
                _customer = null;
                break;
            case long:
                var name = InputBox.Show(this, "Pelanggan baru", "Nama pelanggan:");
                if (string.IsNullOrWhiteSpace(name)) return;
                var phone = InputBox.Show(this, "Pelanggan baru", "No. HP (boleh kosong):");
                try
                {
                    var c = new Customer { Name = name.Trim(), Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim() };
                    c.Id = CustomerService.Save(c);
                    _customer = c;
                }
                catch (Exception ex)
                {
                    Dialog.Info(this, "Pelanggan", ex.Message, DialogKind.Warning);
                    return;
                }
                break;
            case Customer cust:
                _customer = cust;
                break;
        }
        ShowCustomer();
        _txtSearch.Focus();
    }

    /// <summary>
    /// "Lainnya": barang ATK, materai, atau jasa di luar daftar. Semua pengguna boleh (sesuai Aturan Harga Griya Copy);
    /// nama, harga, dan kasir tercatat di nota.
    /// </summary>
    private void AddManualItem()
    {
        var name = InputBox.Show(this, "Lainnya", "Nama barang / jasa (mis. Materai 10.000, Jilid tebal 200 lembar):");
        if (string.IsNullOrWhiteSpace(name)) { _txtSearch.Focus(); return; }
        var priceText = InputBox.Show(this, "Lainnya", "Harga satuan (Rp):");
        if (priceText == null) { _txtSearch.Focus(); return; }
        if (!CurrencyHelper.TryParse(priceText, out var price) || price <= 0) { SetHint("Harga harus angka lebih dari 0."); return; }
        var qtyText = InputBox.Show(this, "Lainnya", "Jumlah:", "1");
        if (qtyText == null) { _txtSearch.Focus(); return; }
        if (!CurrencyHelper.TryParse(qtyText, out var qty) || qty <= 0) { SetHint("Jumlah harus angka lebih dari 0."); return; }

        var line = new CartLine
        {
            ItemType = "SERVICE", IsManual = true, ItemName = name.Trim(), UnitName = "pcs",
            Quantity = qty, UnitPrice = price, LineTotal = price * qty
        };
        _lines.Add(line);
        ClearChange();
        UpdateTotals();
        SelectLast();
        _txtSearch.Focus();
    }

    // ------------------------------------------------------------------ tombol cepat

    /// <summary>
    /// Kelompok tombol cepat: nama kelompok + keterangan singkat, dan nama tombol di dalam kelompok.
    /// Print dipecah menjadi "Print hitam putih" dan "Print warna" agar tidak tertukar.
    /// </summary>
    private static (string Group, string Hint, string Label) QuickGroup(ServiceVariant v)
    {
        var service = v.ServiceName.Trim();
        var name = v.Name.Trim();
        static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
        static string Rest(string s, string prefix) => Cap(s[prefix.Length..].Trim());

        if (service.Equals("Print", StringComparison.OrdinalIgnoreCase))
        {
            if (name.StartsWith("Hitam putih", StringComparison.OrdinalIgnoreCase))
                return ("PRINT HITAM PUTIH", "A4 / F4 · dari file", Bolak(Rest(name, "Hitam putih")));
            if (name.StartsWith("Warna", StringComparison.OrdinalIgnoreCase))
                return ("PRINT WARNA", "A4 / F4 · menurut banyaknya warna", Rest(name, "Warna"));
        }
        var hint = service.ToUpperInvariant() switch
        {
            "FOTOKOPI" => "A4 / F4 · hitam putih",
            "JILID" => "A4 / F4 · harga menurut tebal",
            "LAMINATING" => "per lembar",
            _ => ""
        };
        return (service.ToUpperInvariant(), hint, Bolak(Cap(name)));

        static string Bolak(string s) => s.Equals("2 sisi", StringComparison.OrdinalIgnoreCase) ? "2 sisi (bolak-balik)" : s;
    }

    private void LoadQuickButtons()
    {
        _quick.SuspendLayout();
        _quick.Controls.Clear();
        var groups = new List<(string Group, string Hint, List<Button> Buttons)>();
        foreach (var v in ServiceCatalog.ListVariants(false).Where(x => x.IsQuick))
        {
            var tiers = ServiceCatalog.GetTiers(v.Id);
            var price = tiers.Count > 0 ? CurrencyHelper.Format(tiers.OrderBy(t => t.MinQty).First().Price) : "-";
            if (v.InputMode == InputModes.Thickness) price = "mulai " + price;
            var (group, hint, label) = QuickGroup(v);
            var g = groups.FindIndex(x => x.Group == group);
            if (g < 0) { groups.Add((group, hint, new List<Button>())); g = groups.Count - 1; }
            groups[g].Buttons.Add(MakeQuickButton($"{label}\n{price}", $"{v.ServiceName} {v.Name}", () => AddService(v)));
        }
        groups.Add(("LAINNYA", "barang / jasa lain", new List<Button>
        {
            MakeQuickButton("Isi bebas  (F10)\nnama, harga, jumlah", "Jasa atau barang lain: ketik nama, harga, jumlah", AddManualItem),
            MakeQuickButton("Semua jasa  (F3)\npilih dari daftar", "Pilih jasa dari daftar lengkap", PickService),
        }));

        foreach (var (group, hint, buttons) in groups)
        {
            // Satu kotak per layanan: judul (tebal) + keterangan kecil, lalu tombol-tombolnya sejajar.
            var box = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Theme.Card, Padding = new Padding(8, 6, 2, 2), Margin = new Padding(0, 0, 10, 8), Tag = "ui"
            };
            var title = new Label { AutoSize = true, UseMnemonic = false, Margin = new Padding(1, 0, 3, 4), Tag = "ui", BackColor = Theme.Card };
            title.Text = group;
            title.Font = Theme.SmallBold;
            title.ForeColor = Theme.AccentDark;
            var caption = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), BackColor = Theme.Card, Tag = "ui" };
            caption.Controls.Add(title);
            if (hint.Length > 0)
                caption.Controls.Add(new Label { Text = hint, AutoSize = true, UseMnemonic = false, Font = Theme.Small, ForeColor = Theme.TextMuted, Margin = new Padding(0, 0, 3, 4), Tag = "ui", BackColor = Theme.Card });
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), BackColor = Theme.Card, Tag = "ui" };
            row.Controls.AddRange(buttons.ToArray());
            box.Controls.Add(caption);
            box.Controls.Add(row);
            _quick.Controls.Add(box);
        }
        _quick.ResumeLayout();
        _quick.Resize += (_, _) => FitQuick();
        FitQuick();
    }

    private Button MakeQuickButton(string text, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Width = 136, Height = 50, TabStop = false, Font = Theme.Small,
            Margin = new Padding(0, 0, 6, 6), UseMnemonic = false
        };
        // Baris 1 = nama (dipendekkan dengan "…" bila tidak muat), baris 2 = harga: harga selalu terlihat.
        var parts = text.Split('\n', 2);
        var name = parts[0];
        while (name.Length > 4 && TextRenderer.MeasureText(name, btn.Font).Width > btn.Width - 12)
            name = name[..^2].TrimEnd() + "…";
        btn.Text = parts.Length > 1 ? name + "\n" + parts[1] : name;
        new ToolTip().SetToolTip(btn, tooltip);
        UiKit.StyleButton(btn, BtnKind.Secondary);
        btn.FlatAppearance.MouseOverBackColor = Theme.AccentSoft;
        btn.FlatAppearance.BorderColor = Theme.Border;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private bool _fittingQuick;

    /// <summary>Tinggi panel tombol mengikuti baris kotak layanan (maks ±2,5 baris kotak; sisanya digulung).</summary>
    private void FitQuick()
    {
        if (_fittingQuick || _quick.Controls.Count == 0 || _quick.ClientSize.Width <= 0) return;
        _fittingQuick = true;
        try
        {
            _quick.PerformLayout();
            int bottom = 0, boxH = 0;
            foreach (Control c in _quick.Controls)
            {
                bottom = Math.Max(bottom, c.Bottom + c.Margin.Bottom);
                boxH = Math.Max(boxH, c.Height + c.Margin.Vertical);
            }
            int h = Math.Min(bottom - _quick.AutoScrollPosition.Y, boxH * 5 / 2);
            if (_quick.Height != h) _quick.Height = h;
        }
        finally { _fittingQuick = false; }
    }

    // ------------------------------------------------------------------ tambah item

    private void SearchProduct()
    {
        var q = _txtSearch.Text.Trim();
        if (q.Length == 0) return;
        using var perf = Helpers.Perf.Time("cari/scan barang");

        // Jalur cepat: hasil scan barcode / SKU persis langsung masuk keranjang (pakai indeks).
        var results = ProductService.FindExact(q);
        if (results.Count != 1)
        {
            results = ProductService.Search(q, false);
            var exact = results.Where(p => string.Equals(p.Sku, q, StringComparison.OrdinalIgnoreCase)
                                        || string.Equals(p.Barcode, q, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count == 1) results = exact;
        }

        Product? chosen = null;
        if (results.Count == 0) { NotFound(q); return; }
        if (results.Count == 1) chosen = results[0];
        else
        {
            using var dlg = new FrmPilihItem("Pilih barang",
                results.Select(p => ($"{p.Name}   [{p.Sku}]   stok {p.Stock} {p.BaseUnit}   {CurrencyHelper.Format(p.SellPrice)}", (object)p)));
            if (dlg.ShowDialog(this) == DialogResult.OK) chosen = dlg.SelectedTag as Product;
        }

        _txtSearch.Clear();
        if (chosen != null) AddProduct(chosen);
        _txtSearch.Focus();
    }

    private void AddProduct(Product p)
    {
        var existing = _lines.FirstOrDefault(l => l.ProductId == p.Id && l.QtyInBase == 1 && l.OverridePrice == null && l.Note.Length == 0);
        if (existing != null)
        {
            existing.Quantity++;
            existing.Recalculate(_mode);
            _lines.ResetItem(_lines.IndexOf(existing));
        }
        else
        {
            _lines.Add(new CartLine
            {
                ItemType = "PRODUCT", ProductId = p.Id, ItemName = p.Name, UnitName = p.BaseUnit,
                Quantity = 1, QtyInBase = 1, UnitPrice = p.SellPrice, UnitCost = p.AvgCost,
                LineTotal = p.SellPrice, Product = p, Units = ProductService.GetUnits(p.Id)
            });
        }
        ClearChange();
        UpdateTotals();
        SetHint($"{p.Name}: stok {p.Stock} {p.BaseUnit}");
        SelectLast();
    }

    private void AddService(ServiceVariant v)
    {
        var tiers = ServiceCatalog.GetTiers(v.Id);
        if (tiers.Count == 0) { SetHint($"{v.FullName} belum punya tarif."); return; }

        switch (v.InputMode)
        {
            case InputModes.Pages: AddByPages(v, tiers); return;
            case InputModes.Thickness: AddByThickness(v, tiers); return;
        }

        // Jumlah langsung: baris yang sudah ada -> ubah jumlahnya; baris baru -> jumlah 1 lalu langsung bisa diketik.
        var existing = _lines.FirstOrDefault(l => l.VariantId == v.Id && l.OverridePrice == null && l.Note.Length == 0);
        if (existing != null) { BeginQtyEdit(existing); return; }

        var line = NewServiceLine(v, tiers, 1, 0);
        _lines.Add(line);
        ClearChange();
        UpdateTotals();
        BeginQtyEdit(line);
    }

    private static CartLine NewServiceLine(ServiceVariant v, List<PriceTier> tiers, long qty, long size) => new()
    {
        ItemType = "SERVICE", VariantId = v.Id, BaseName = v.FullName, ItemName = v.FullName, UnitName = v.Unit,
        Quantity = qty, UnitCost = v.UnitCost, Tiers = tiers,
        MaterialProductId = v.MaterialProductId, MaterialQty = v.MaterialQty,
        InputMode = v.InputMode, PriceGroup = v.PriceGroup, PackQty = v.PackQty, PackPrice = v.PackPrice, Size = size,
        BonPrice = v.BonPrice
    };

    /// <summary>
    /// Tambah jumlah ke baris varian yang sama (tebal sama untuk jilid, keterangan sama), atau buat baris baru.
    /// Keterangan berbeda (mis. "Perbup 38" dan "Perda 28") = baris terpisah agar nota rinci per dokumen.
    /// </summary>
    private static int MergeOrAdd(IList<CartLine> lines, ServiceVariant v, List<PriceTier> tiers, long qty, long size, string note = "")
    {
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            if (l.VariantId == v.Id && l.OverridePrice == null && !l.IsManual && l.Size == size && l.SameNote(note))
            {
                l.Quantity += qty;
                return i;
            }
        }
        var line = NewServiceLine(v, tiers, qty, size);
        line.Note = note.Trim();
        lines.Add(line);
        return lines.Count - 1;
    }

    /// <summary>Keterangan terakhir yang diketik (mis. "Perbup 38"), diisikan lagi untuk jasa berikutnya (jilid dokumen yang sama).</summary>
    private string _lastNote = "";

    /// <summary>F12: beri / ubah keterangan baris terpilih (mis. nama dokumen). Kosongkan untuk menghapus.</summary>
    private void EditNote()
    {
        var line = Selected;
        if (line == null) { SetHint("Pilih baris di keranjang dulu, lalu tekan F12 untuk memberi keterangan."); return; }
        var text = InputBox.Show(this, "Keterangan baris", "Keterangan di nota, mis. Perbup 38 (kosongkan untuk menghapus):", line.Note);
        if (text == null) { _txtSearch.Focus(); return; }
        text = text.Trim();
        if (text.Length > 40) text = text[..40];

        if (line.BaseName.Length == 0) line.BaseName = line.ItemName;   // barang / item bebas: simpan nama asli sekali
        line.Note = text;
        if (!line.IsTieredService) line.ItemName = line.Label(line.BaseName);
        if (text.Length > 0) _lastNote = text;
        _lines.ResetItem(_lines.IndexOf(line));
        UpdateTotals();
        SetHint(text.Length > 0 ? $"Keterangan \"{text}\" ditambahkan." : "Keterangan dihapus.");
        _txtSearch.Focus();
    }

    /// <summary>Tambahan total nota bila 'apply' dijalankan, dihitung pada salinan keranjang (harga partai ikut diperhitungkan).</summary>
    private long PreviewDelta(Action<List<CartLine>> apply)
    {
        var copy = _lines.Select(l => l.Clone()).ToList();
        PricingService.PriceCart(copy, _mode);
        long before = copy.Sum(l => l.LineTotal);
        apply(copy);
        PricingService.PriceCart(copy, _mode);
        return copy.Sum(l => l.LineTotal) - before;
    }

    private void ApplyToCart(Action<List<CartLine>> apply)
    {
        // Terapkan pada daftar biasa dulu, lalu salin ke BindingList agar tabel tersegarkan baris per baris.
        var list = _lines.ToList();
        int before = list.Count;
        apply(list);
        for (int i = 0; i < before; i++) _lines.ResetItem(i);
        for (int i = before; i < list.Count; i++) _lines.Add(list[i]);
        ClearChange();
        UpdateTotals();
        SelectLast();
        _txtSearch.Focus();
    }

    /// <summary>Fotokopi / print: kasir mengisi halaman dan rangkap; lembar (dan sisa halaman ganjil 2 sisi) dihitung otomatis.</summary>
    private void AddByPages(ServiceVariant v, List<PriceTier> tiers)
    {
        ServiceVariant? odd = null;
        List<PriceTier>? oddTiers = null;
        if (v.IsDuplex)
        {
            odd = ServiceCatalog.GetVariant(v.OddVariantId!.Value);
            oddTiers = odd == null ? null : ServiceCatalog.GetTiers(odd.Id);
            if (odd == null || oddTiers!.Count == 0) { SetHint($"Varian halaman ganjil untuk {v.FullName} belum diatur (menu Atur Harga)."); return; }
        }

        FrmJumlahJasa? dlgRef = null;
        string NoteNow() => dlgRef?.CurrentNote ?? _lastNote;

        void Apply(List<CartLine> lines, long pages, long copies, string note)
        {
            var (duplex, single) = PricingService.SplitPages(pages, copies, odd != null);
            if (duplex > 0) MergeOrAdd(lines, v, tiers, duplex, 0, note);
            if (single > 0) MergeOrAdd(lines, odd ?? v, odd != null ? oddTiers! : tiers, single, 0, note);
        }

        string Describe(long pages, long copies)
        {
            var (duplex, single) = PricingService.SplitPages(pages, copies, odd != null);
            var sheets = odd == null
                ? $"= {single:N0} lembar"
                : single == 0 ? $"= {duplex:N0} lembar bolak-balik"
                : duplex == 0 ? $"= {single:N0} lembar 1 sisi"
                : $"= {duplex:N0} lembar bolak-balik + {single:N0} lembar 1 sisi (halaman ganjil)";
            return $"{pages:N0} halaman × {copies:N0} rangkap\n{sheets}";
        }

        // "Hitung dari uang": halaman terbanyak (rangkap 1) yang harganya tidak melebihi uang pembeli,
        // memakai hitungan keranjang yang sama (paket, partai per nota, halaman ganjil 2 sisi).
        (long, string) FromMoney(long amount)
        {
            long cheapest = PricingService.CheapestUnitPrice(tiers, v.PackQty, v.PackPrice);
            if (odd != null) cheapest = Math.Min(cheapest, PricingService.CheapestUnitPrice(oddTiers!, odd.PackQty, odd.PackPrice));
            long upper = Math.Min(amount / cheapest * 2 + 2, 20_000);
            var note = NoteNow();
            long pages = PricingService.MaxCountWithin(amount, upper, n => PreviewDelta(lines => Apply(lines, n, 1, note)));
            if (pages == 0) return (0, $"Uang {CurrencyHelper.Format(amount)} belum cukup untuk 1 halaman.");
            long cost = PreviewDelta(lines => Apply(lines, pages, 1, note));
            return (pages, $"Uang {CurrencyHelper.Format(amount)} → {pages:N0} halaman, kembali {CurrencyHelper.Format(amount - cost)}");
        }

        using var dlg = new FrmJumlahJasa(v.FullName, "Jumlah halaman", "Rangkap", 1, (p, c) =>
        {
            long delta = PreviewDelta(lines => Apply(lines, p, c, NoteNow()));
            return (true, Describe(p, c) + $"\nTambah ke nota: {CurrencyHelper.Format(delta)}");
        }, FromMoney, _lastNote);
        dlgRef = dlg;
        if (dlg.ShowDialog(this) != DialogResult.OK) { _txtSearch.Focus(); return; }

        _lastNote = dlg.Note;
        ApplyToCart(lines => Apply(lines, dlg.Value1, dlg.Value2, dlg.Note));
        SetHint($"{(dlg.Note.Length > 0 ? dlg.Note + ": " : "")}{v.FullName}: {Describe(dlg.Value1, dlg.Value2).Replace("\n", " ")}");
    }

    /// <summary>Jilid: harga per buku dipilih dari tebal dokumen. Lebih tebal dari batas -> pakai Lainnya.</summary>
    private void AddByThickness(ServiceVariant v, List<PriceTier> tiers)
    {
        string? TooThick(long size) => v.MaxSize > 0 && size > v.MaxSize
            ? $"Lebih dari {v.MaxSize} lembar: harga disepakati dulu dengan pembeli, lalu masukkan lewat Lainnya (F10)."
            : null;

        using var dlg = new FrmJumlahJasa(v.FullName, "Tebal dokumen (lembar)", "Jumlah buku", 1, (size, books) =>
        {
            var err = TooThick(size);
            if (err != null) return (false, err);
            var price = PricingService.PriceBySize(tiers, size);
            return (true, $"{size:N0} lembar: {CurrencyHelper.Format(price)} per buku\n" +
                          $"{books:N0} buku = {CurrencyHelper.Format(price * books)}");
        }, note: _lastNote);
        if (dlg.ShowDialog(this) != DialogResult.OK) { _txtSearch.Focus(); return; }

        _lastNote = dlg.Note;
        ApplyToCart(lines => MergeOrAdd(lines, v, tiers, dlg.Value2, dlg.Value1, dlg.Note));
        SetHint($"{(dlg.Note.Length > 0 ? dlg.Note + ": " : "")}{v.FullName} {dlg.Value1} lembar × {dlg.Value2} buku");
    }

    private void PickService()
    {
        var variants = ServiceCatalog.ListVariants(false);
        if (variants.Count == 0) { SetHint("Belum ada jasa. Isi di menu Atur Harga."); return; }
        using var dlg = new FrmPilihItem("Pilih jasa",
            variants.Select(v => ($"{v.ServiceName}  -  {v.Name}  ({v.Unit})", (object)v)));
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedTag is ServiceVariant sv) AddService(sv);
    }

    // ------------------------------------------------------------------ ubah baris

    private CartLine? Selected => _grid.CurrentRow?.DataBoundItem as CartLine;

    /// <summary>Klik kanan baris keranjang: pilih baris itu lalu tampilkan menu ubah / hapus.</summary>
    private void SetupCartMenu()
    {
        var menu = new ContextMenuStrip { Font = Theme.Body, ShowImageMargin = false };
        var miQty = new ToolStripMenuItem("Ubah jumlah", null, (_, _) => { if (Selected is { } l) BeginQtyEdit(l); }) { ShortcutKeyDisplayString = "F7" };
        var miNote = new ToolStripMenuItem("Keterangan (mis. Perbup 38)", null, (_, _) => EditNote()) { ShortcutKeyDisplayString = "F12" };
        var miUnit = new ToolStripMenuItem("Ganti satuan", null, (_, _) => ChangeUnit()) { ShortcutKeyDisplayString = "F5" };
        var miPrice = new ToolStripMenuItem("Ubah harga (Pemilik)", null, (_, _) => OverridePrice()) { ShortcutKeyDisplayString = "F6" };
        var miDel = new ToolStripMenuItem("Hapus baris", null, (_, _) => DeleteLine()) { ShortcutKeyDisplayString = "Del", ForeColor = Theme.Danger };
        menu.Items.AddRange(new ToolStripItem[] { miQty, miNote, miUnit, miPrice, new ToolStripSeparator(), miDel });
        menu.Opening += (_, e) =>
        {
            var line = Selected;
            if (line == null) { e.Cancel = true; return; }
            miUnit.Visible = line.Product != null;   // satuan hanya untuk barang
            miPrice.Visible = _isOwner;
        };

        _grid.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.RowIndex >= _lines.Count) return;
            if (_grid.IsCurrentCellInEditMode) _grid.EndEdit();
            _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[Math.Max(0, e.ColumnIndex)];
            _grid.Rows[e.RowIndex].Selected = true;
        };
        _grid.CellMouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.RowIndex >= _lines.Count) return;
            menu.Show(Cursor.Position);
        };
    }

    /// <summary>Geser pilihan satu halaman ke atas (-1) atau ke bawah (+1); tabel ikut menggulung.</summary>
    private void ScrollCart(int dir)
    {
        if (_grid.Rows.Count == 0) return;
        int page = Math.Max(1, _grid.DisplayedRowCount(false) - 1);
        int cur = _grid.CurrentRow?.Index ?? 0;
        int next = Math.Min(Math.Max(cur + dir * page, 0), _grid.Rows.Count - 1);
        _grid.CurrentCell = _grid.Rows[next].Cells[0];
    }

    private void UpdateCartCount()
    {
        int n = _lines.Count;
        int cur = (_grid.CurrentRow?.Index ?? -1) + 1;
        _lblCount.Text = n == 0 ? "" : $"{n} baris   ·   terpilih baris {Math.Max(cur, 1)}   ·   PageUp / PageDown untuk menggulung";
    }

    private void SelectLast()
    {
        if (_grid.Rows.Count == 0) return;
        _grid.CurrentCell = _grid.Rows[^1].Cells[0];
    }

    private void BeginQtyEdit(CartLine line)
    {
        var idx = _lines.IndexOf(line);
        if (idx < 0) return;
        _grid.Focus();
        _grid.CurrentCell = _grid.Rows[idx].Cells["Quantity"];
        _grid.BeginEdit(true);
    }

    private void OnQtyEdited(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _lines.Count) return;
        var line = _lines[rowIndex];
        if (line.Quantity <= 0) { line.Quantity = 1; SetHint("Jumlah minimal 1. Untuk menghapus baris tekan Del."); }
        line.Recalculate(_mode);
        _lines.ResetItem(rowIndex);
        UpdateTotals();
        _txtSearch.Focus();
    }

    private void ChangeUnit()
    {
        var line = Selected;
        if (line?.Product == null) { SetHint("Ganti satuan hanya untuk barang."); return; }
        var p = line.Product;

        var options = new List<(string, object)> { ($"{p.BaseUnit}  -  {CurrencyHelper.Format(p.SellPrice)}  (satuan terkecil)", 0L) };
        options.AddRange(line.Units.Select(u => ((string)$"{u.UnitName}  (isi {u.QtyInBase} {p.BaseUnit})  -  {CurrencyHelper.Format(u.SellPrice)}", (object)u.Id)));
        using var dlg = new FrmPilihItem("Pilih satuan", options);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.SelectedTag is not long pick) return;

        if (pick == 0)
        {
            line.UnitName = p.BaseUnit; line.QtyInBase = 1; line.UnitPrice = p.SellPrice;
        }
        else
        {
            var u = line.Units.First(x => x.Id == pick);
            line.UnitName = u.UnitName; line.QtyInBase = u.QtyInBase; line.UnitPrice = u.SellPrice;
        }
        line.UnitCost = p.AvgCost * line.QtyInBase;
        line.OverridePrice = null;
        line.Recalculate(_mode);
        _lines.ResetItem(_lines.IndexOf(line));
        UpdateTotals();
    }

    private void OverridePrice()
    {
        if (!_isOwner) { SetHint("Hanya Pemilik yang boleh mengubah harga."); return; }
        var line = Selected;
        if (line == null) return;

        var text = InputBox.Show(this, "Ubah harga",
            $"Harga per {line.UnitName} untuk \"{line.ItemName}\".\nKosongkan untuk kembali ke harga normal.",
            line.IsManual ? line.UnitPrice.ToString() : line.OverridePrice?.ToString() ?? "");
        if (text == null) return;

        if (line.IsManual)
        {
            if (CurrencyHelper.TryParse(text, out var mp) && mp > 0) line.UnitPrice = mp;
            else { SetHint("Harga harus angka lebih dari 0."); return; }
        }
        else if (string.IsNullOrWhiteSpace(text)) line.OverridePrice = null;
        else if (CurrencyHelper.TryParse(text, out var price)) line.OverridePrice = price;
        else { SetHint("Harga harus berupa angka."); return; }

        line.Recalculate(_mode);
        _lines.ResetItem(_lines.IndexOf(line));
        UpdateTotals();
    }

    private void SetDiscount()
    {
        var subtotal = _lines.Sum(l => l.LineTotal);
        if (subtotal == 0) { SetHint("Isi keranjang dulu."); return; }
        var text = InputBox.Show(this, "Diskon", $"Diskon transaksi (Rp). Subtotal {CurrencyHelper.Format(subtotal)}.", _discount.ToString());
        if (text == null) return;
        if (string.IsNullOrWhiteSpace(text)) _discount = 0;
        else if (CurrencyHelper.TryParse(text, out var d) && d <= subtotal) _discount = d;
        else { SetHint("Diskon tidak valid (harus angka dan tidak melebihi subtotal)."); return; }
        UpdateTotals();
    }

    private void DeleteLine()
    {
        var line = Selected;
        if (line == null) return;
        _lines.Remove(line);
        UpdateTotals();
        _txtSearch.Focus();
    }

    // ------------------------------------------------------------------ total & bayar

    private void UpdateTotals()
    {
        // Harga jasa bergantung pada baris lain (harga partai per nota): hitung ulang seluruh keranjang.
        foreach (var i in PricingService.PriceCart(_lines, _mode)) _lines.ResetItem(i);
        var subtotal = _lines.Sum(l => l.LineTotal);
        if (_discount > subtotal) _discount = subtotal;
        _lblSubtotal.Text = CurrencyHelper.Format(subtotal);
        _lblDiscount.Text = (_discount > 0 ? "- " : "") + CurrencyHelper.Format(_discount);
        _lblEmpty.Visible = _lines.Count == 0;
        UpdateCartCount();
        var total = subtotal - _discount;
        _lblTotal.Text = CurrencyHelper.Format(total);
        FitTotalFont();
        if (_order != null)
        {
            _lblDp.Text = CurrencyHelper.Format(_dp);
            _lblDue.Text = CurrencyHelper.Format(Math.Max(total - _dp, 0));
        }
        else { _lblDp.Text = ""; _lblDue.Text = ""; }
    }

    private static readonly Dictionary<float, Font> TotalFonts = new();

    /// <summary>Angka TOTAL dikecilkan bertahap bila tidak muat (nominal jutaan / layar kecil), agar tidak terpotong.</summary>
    private void FitTotalFont()
    {
        float size = Theme.Total.Size;
        Font f = Theme.Total;
        while (size > 16f && TextRenderer.MeasureText(_lblTotal.Text, f).Width > _lblTotal.Width - 6)
        {
            size -= 2f;
            if (!TotalFonts.TryGetValue(size, out f!))
                TotalFonts[size] = f = new Font(Theme.FontName, size, FontStyle.Bold);
        }
        if (!ReferenceEquals(_lblTotal.Font, f)) _lblTotal.Font = f;
    }

    private void Pay()
    {
        if (_grid.IsCurrentCellInEditMode) _grid.EndEdit();
        if (_lines.Count == 0) { SetHint("Keranjang kosong."); return; }
        SetBon(false);     // harga biasa dulu; harga bon baru dipakai bila kasir memilih bayar sebagian

        var total = _lines.Sum(l => l.LineTotal) - _discount;
        var due = total - _dp;

        if (_order != null && due < 0)
        {
            Dialog.Info(this, "DP melebihi total", $"DP (Rp {_dp:N0}) lebih besar dari total nota (Rp {total:N0}).\n\n" +
                            "Tambah item/ubah harga sampai total minimal sama dengan DP, atau tutup layar ini lalu batalkan pesanan " +
                            "(DP akan dicatat sebagai dikembalikan).", DialogKind.Warning);
            return;
        }

        if (due == 0)
        {
            // Sudah lunas oleh DP: tidak ada uang yang diterima lagi.
            if (!Dialog.Confirm(this, "Lunas oleh DP", $"Total {CurrencyHelper.Format(total)} sudah lunas oleh DP. Simpan nota?", "Simpan nota", "Batal"))
            { _txtSearch.Focus(); return; }
            SaveSale("TUNAI", 0, 0, false);
            return;
        }

        // Tagihan bila nota jadi bon (bayar sebagian / belum bayar): jasa yang punya harga bon memakai harga itu.
        var bonCopy = _lines.Select(l => { var c = l.Clone(); c.Bon = true; return c; }).ToList();
        PricingService.PriceCart(bonCopy, _mode);
        long dueBon = Math.Max(0, bonCopy.Sum(l => l.LineTotal) - _discount - _dp);

        using var dlg = new FrmBayar(due, _customer != null, dueBon);
        if (dlg.ShowDialog(this) != DialogResult.OK) { _txtSearch.Focus(); return; }
        SetBon(dlg.IsBon);
        SaveSale(dlg.Method, dlg.Received, dlg.PaidNow, false);
    }

    /// <summary>Tandai seluruh keranjang sebagai bon (atau bukan), lalu hitung ulang harganya.</summary>
    private void SetBon(bool bon)
    {
        if (_lines.All(l => l.Bon == bon)) return;
        foreach (var l in _lines) l.Bon = bon;
        UpdateTotals();
    }

    private void SaveSale(string method, long received, long paidNow, bool allowNegative)
    {
        try
        {
            using var perf = Helpers.Perf.Time("simpan nota");
            var r = SalesService.Save(new SaleRequest
            {
                Lines = _lines.ToList(), Discount = _discount, Method = method, Received = received, PaidNow = paidNow,
                CustomerId = _customer is { Id: > 0 } ? _customer.Id : null,
                OrderId = _order?.Id, AllowNegative = allowNegative, UserId = AuthService.CurrentUser!.Id
            });

            _lines.Clear();
            _discount = 0;
            _lastNote = "";
            UpdateTotals();
            if (r.Remaining > 0)
            {
                ShowChange("BELUM LUNAS\nSisa " + CurrencyHelper.Format(r.Remaining), Theme.Danger, Theme.DangerSoft);
            }
            else
            {
                ShowChange(r.Change > 0 ? "KEMBALIAN\n" + CurrencyHelper.Format(r.Change) : "LUNAS", Theme.Ok, Theme.AccentSoft);
            }
            SetHint($"Tersimpan: {r.InvoiceNo}\nTotal {CurrencyHelper.Format(r.Total)}\nF11 = cetak / lihat nota");
            _lastSaleId = r.SaleId;
            // Cetak otomatis: tanpa kotak pesan (alur kasir tetap cepat), cukup keterangan printer di bawah ringkasan.
            if (SettingsService.Get("auto_print_receipt") == "1" && FrmStruk.TryPrint(this, r.SaleId) is string printer)
                SetHint($"Tersimpan: {r.InvoiceNo}\nTotal {CurrencyHelper.Format(r.Total)}\nNota dikirim ke printer \"{printer}\"");

            if (_order != null)
            {
                Dialog.Info(this, "Pesanan diambil",
                    _lblChange.Text.Replace("\n", ": ") + $"\n\nNota {r.InvoiceNo} tersimpan. Pesanan {_order.OrderNo} selesai diambil.");
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
            if (_customer != null) { _customer = null; ShowCustomer(); }
        }
        catch (InsufficientStockException ex)
        {
            var msg = "Stok tidak cukup:\n\n" + string.Join("\n", ex.Problems);
            if (_isOwner)
            {
                if (Dialog.Confirm(this, "Stok kurang", msg + "\n\nTetap simpan (stok akan menjadi minus)?", "Tetap simpan", "Batal", DialogKind.Danger))
                    SaveSale(method, received, paidNow, true);
            }
            else
            {
                Dialog.Info(this, "Stok kurang", msg + "\n\nHubungi Pemilik.", DialogKind.Warning);
            }
        }
        catch (Exception ex)
        {
            Dialog.Info(this, "Kasir", "Transaksi GAGAL disimpan. Tidak ada data yang berubah.\n\n" + ex.Message, DialogKind.Error);
        }
        _txtSearch.Focus();
    }

    // ------------------------------------------------------------------ tombol keyboard

    private void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.PageUp: ScrollCart(-1); break;
            case Keys.PageDown: ScrollCart(1); break;
            case Keys.F2: _txtSearch.Focus(); _txtSearch.SelectAll(); break;
            case Keys.F3: PickService(); break;
            case Keys.F4: PickCustomer(); break;
            case Keys.F5: ChangeUnit(); break;
            case Keys.F6: OverridePrice(); break;
            case Keys.F7: if (Selected != null) BeginQtyEdit(Selected); break;
            case Keys.F8: SetDiscount(); break;
            case Keys.F9: Pay(); break;
            case Keys.F10: AddManualItem(); break;
            case Keys.F11: ShowLastReceipt(); break;
            case Keys.F12: EditNote(); break;
            case Keys.Delete:
                if (_grid.Focused && !_grid.IsCurrentCellInEditMode) DeleteLine();
                else return;
                break;
            case Keys.Escape:
                if (_grid.IsCurrentCellInEditMode) { _grid.CancelEdit(); }
                else if (_lines.Count > 0)
                {
                    if (ConfirmClear()) { _lines.Clear(); _discount = 0; _lastNote = ""; UpdateTotals(); }
                    _txtSearch.Focus();
                }
                else Close();
                break;
            default: return;
        }
        e.Handled = true;
        e.SuppressKeyPress = true;
    }

    private void ShowLastReceipt()
    {
        if (_lastSaleId == 0) { SetHint("Belum ada nota yang disimpan pada sesi ini. Nota lama: menu Riwayat."); return; }
        using var dlg = new FrmStruk(_lastSaleId);
        dlg.ShowDialog(this);
        _txtSearch.Focus();
    }

    private void SetHint(string text) => _lblHint.Text = text;

    /// <summary>Kembalian / sisa ditampilkan besar dengan latar berwarna sampai barang berikutnya discan.</summary>
    private void ShowChange(string text, Color fore, Color back)
    {
        _lblChange.Text = text;
        _lblChange.ForeColor = fore;
        _lblChange.BackColor = back;
    }

    private void ClearChange()
    {
        _lblChange.Text = "";
        _lblChange.BackColor = Theme.Card;
    }

    private readonly System.Windows.Forms.Timer _flash = new() { Interval = 900 };

    /// <summary>Barang tidak ditemukan: bunyi + kotak cari berkedip merah agar kasir langsung sadar.</summary>
    private void NotFound(string q)
    {
        System.Media.SystemSounds.Exclamation.Play();
        SetHint($"\"{q}\" tidak ditemukan.");
        _txtSearch.BackColor = Theme.DangerSoft;
        _txtSearch.SelectAll();
        _flash.Stop();
        _flash.Tick -= ResetSearchColor;
        _flash.Tick += ResetSearchColor;
        _flash.Start();
    }

    private void ResetSearchColor(object? sender, EventArgs e)
    {
        _flash.Stop();
        _txtSearch.BackColor = Theme.Card;
    }
}
