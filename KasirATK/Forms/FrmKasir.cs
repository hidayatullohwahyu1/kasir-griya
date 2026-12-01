using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;
using KasirATK.UI;

namespace KasirATK.Forms;

/// <summary>
/// Layar kasir. F2 cari barang | F3 pilih jasa | F4 pelanggan | F5 ganti satuan | F6 ubah harga (Pemilik) |
/// F7 ubah jumlah | F8 diskon | F9 bayar | F10 item manual (Pemilik) | Del hapus baris | Esc batal.
/// Mode pesanan: FrmKasir(order) = pengambilan pesanan; DP yang sudah masuk dipotong dari tagihan.
/// Alur fotokopi: klik tombol cepat -> ketik jumlah -> Enter -> F9 -> ketik uang -> Enter.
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
    private readonly FlowLayoutPanel _quick = new() { Dock = DockStyle.Top, Height = 96, AutoScroll = true, Padding = new Padding(0), BackColor = Theme.Bg, Tag = "ui" };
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
    private readonly Button _btnPrint = UiKit.MakeButton("Cetak nota  F11", BtnKind.Secondary, 40);
    private readonly Button _btnQty = UiKit.MakeButton("Jumlah  F7", BtnKind.Secondary, 36, Theme.Body);
    private readonly Button _btnDisc = UiKit.MakeButton("Diskon  F8", BtnKind.Secondary, 36, Theme.Body);
    private readonly Button _btnDel = UiKit.MakeButton("Hapus baris", BtnKind.Secondary, 36, Theme.Body);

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
        _btnCancel.Width = 106; _btnPrint.Width = 222;
        foreach (var b in new[] { _btnCancel, _btnPrint }) { b.Margin = new Padding(3, 3, 3, 3); big.Controls.Add(b); }
        flow.Controls.Add(big);

        flow.Controls.Add(_lblChange);
        flow.Controls.Add(_lblHint);
        flow.Controls.Add(_lblKeys = new Label
        {
            AutoSize = false, Width = 340, Height = 84, ForeColor = Theme.TextMuted, Font = Theme.Small, UseMnemonic = false, Tag = "ui",
            Text = "F2 cari  •  F3 pilih jasa  •  F4 pelanggan\nF5 satuan  •  F6 ubah harga (Pemilik)\nF7 / klik sel kuning = ubah jumlah\nF8 diskon  •  F9 bayar  •  F10 item manual (Pemilik)\nF11 cetak nota  •  Del hapus baris  •  Esc kosongkan / tutup"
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
        _btnCancel.Click += (_, _) => ClearCart();
        _grid.CellEndEdit += (_, e) => OnQtyEdited(e.RowIndex);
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
        _lines.Clear(); _discount = 0; UpdateTotals();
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

    private void AddManualItem()
    {
        if (!_isOwner) { SetHint("Hanya Pemilik yang boleh menambah item manual."); return; }
        var name = InputBox.Show(this, "Item manual", "Nama pekerjaan / barang (mis. Cetak undangan 100 lembar):");
        if (string.IsNullOrWhiteSpace(name)) return;
        var priceText = InputBox.Show(this, "Item manual", "Harga (Rp) per satuan:");
        if (priceText == null) return;
        if (!CurrencyHelper.TryParse(priceText, out var price) || price <= 0) { SetHint("Harga harus angka lebih dari 0."); return; }

        var line = new CartLine
        {
            ItemType = "SERVICE", IsManual = true, ItemName = name.Trim(), UnitName = "pekerjaan",
            Quantity = 1, UnitPrice = price, LineTotal = price
        };
        _lines.Add(line);
        ClearChange();
        UpdateTotals();
        SelectLast();
    }

    // ------------------------------------------------------------------ tombol cepat

    private void LoadQuickButtons()
    {
        _quick.Controls.Clear();
        foreach (var v in ServiceCatalog.ListVariants(false).Where(x => x.IsQuick))
        {
            var tiers = ServiceCatalog.GetTiers(v.Id);
            var price = tiers.Count > 0 ? CurrencyHelper.Format(tiers.OrderBy(t => t.MinQty).First().Price) : "-";
            var btn = new Button
            {
                Text = $"{v.ServiceName}\n{v.Name}\n{price}", Width = 168, Height = 82, TabStop = false,
                Font = Theme.Body, Margin = new Padding(0, 0, 10, 0)
            };
            UiKit.StyleButton(btn, BtnKind.Secondary);
            btn.FlatAppearance.MouseOverBackColor = Theme.AccentSoft;
            btn.FlatAppearance.BorderColor = Theme.Border;
            btn.Click += (_, _) => AddService(v);
            _quick.Controls.Add(btn);
        }
        if (_quick.Controls.Count == 0)
            _quick.Controls.Add(new Label
            {
                Text = "Belum ada tombol cepat. Di menu Jasa & Tarif, centang \"Tampil sebagai tombol cepat\" pada varian jasa (atau klik Isi contoh jasa).",
                AutoSize = true, ForeColor = Theme.TextMuted
            });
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
        var existing = _lines.FirstOrDefault(l => l.ProductId == p.Id && l.QtyInBase == 1 && l.OverridePrice == null);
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
        var existing = _lines.FirstOrDefault(l => l.VariantId == v.Id);
        if (existing != null) { BeginQtyEdit(existing); return; }

        var tiers = ServiceCatalog.GetTiers(v.Id);
        if (tiers.Count == 0) { SetHint($"{v.Name} belum punya tarif."); return; }

        var line = new CartLine
        {
            ItemType = "SERVICE", VariantId = v.Id, ItemName = $"{v.ServiceName} {v.Name}", UnitName = v.Unit,
            Quantity = 1, UnitCost = v.UnitCost, Tiers = tiers,
            MaterialProductId = v.MaterialProductId, MaterialQty = v.MaterialQty
        };
        line.Recalculate(_mode);
        _lines.Add(line);
        ClearChange();
        UpdateTotals();
        BeginQtyEdit(line);
    }

    private void PickService()
    {
        var variants = ServiceCatalog.ListVariants(false);
        if (variants.Count == 0) { SetHint("Belum ada jasa. Isi di menu Jasa & Tarif."); return; }
        using var dlg = new FrmPilihItem("Pilih jasa",
            variants.Select(v => ($"{v.ServiceName}  -  {v.Name}  ({v.Unit})", (object)v)));
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedTag is ServiceVariant sv) AddService(sv);
    }

    // ------------------------------------------------------------------ ubah baris

    private CartLine? Selected => _grid.CurrentRow?.DataBoundItem as CartLine;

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

        using var dlg = new FrmBayar(due, _customer != null);
        if (dlg.ShowDialog(this) != DialogResult.OK) { _txtSearch.Focus(); return; }
        SaveSale(dlg.Method, dlg.Received, dlg.PaidNow, false);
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
            if (SettingsService.Get("auto_print_receipt") == "1") FrmStruk.TryPrint(this, r.SaleId);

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
            case Keys.Delete:
                if (_grid.Focused && !_grid.IsCurrentCellInEditMode) DeleteLine();
                else return;
                break;
            case Keys.Escape:
                if (_grid.IsCurrentCellInEditMode) { _grid.CancelEdit(); }
                else if (_lines.Count > 0)
                {
                    if (ConfirmClear()) { _lines.Clear(); _discount = 0; UpdateTotals(); }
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
