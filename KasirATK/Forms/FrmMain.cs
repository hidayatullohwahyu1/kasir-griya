using System.ComponentModel;
using Dapper;
using KasirATK.Data;
using KasirATK.Services;
using KasirATK.UI;

namespace KasirATK.Forms;

/// <summary>
/// Menu utama bergaya dashboard: title bar kustom, sidebar gelap di kiri,
/// kartu ringkasan hari ini, daftar transaksi terbaru, dan peringatan yang perlu ditangani.
/// </summary>
public class FrmMain : ThemedForm
{
    protected override bool Frameless => true;

    private class RecentSale
    {
        public string Time { get; set; } = "";
        public string InvoiceNo { get; set; } = "";
        public string? CustomerName { get; set; }
        public long Total { get; set; }
        public string Status { get; set; } = "";
    }

    private readonly bool _isOwner = AuthService.CurrentUser?.IsOwner == true;

    // sidebar
    private readonly Label _lblStore = new() { AutoSize = false, Dock = DockStyle.Bottom, Height = 18, ForeColor = Theme.SidebarMuted, Font = Theme.Small, UseMnemonic = false, Tag = "ui" };
    private readonly Label _lblUser = new() { AutoSize = false, Dock = DockStyle.Bottom, Height = 36, ForeColor = Theme.SidebarText, Font = Theme.Small, UseMnemonic = false, Padding = new Padding(16, 6, 0, 0), Tag = "ui" };

    // konten
    private readonly Label _lblHello = new() { AutoSize = true, Font = Theme.H1, ForeColor = Theme.Text, UseMnemonic = false, Tag = "ui" };
    private readonly Label _lblDate = new() { AutoSize = true, Font = Theme.Body, ForeColor = Theme.TextMuted, UseMnemonic = false, Tag = "ui" };
    private readonly KpiCard _kOmzet = new(), _kTrx = new(), _kPiutang = new(), _kPesanan = new(), _kKas = new();
    private readonly KpiCard _kTunai = new() { MinimumSize = new Size(120, 80) }, _kTransfer = new() { MinimumSize = new Size(120, 80) }, _kQris = new() { MinimumSize = new Size(120, 80) };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, Tag = "ui"
    };
    private readonly FlowLayoutPanel _alerts = new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Card, Tag = "ui"
    };
    private readonly Label _lblGridInfo = new() { AutoSize = true, Font = Theme.H2, ForeColor = Theme.Text, Text = "Transaksi hari ini", UseMnemonic = false, Tag = "ui" };

    public FrmMain()
    {
        Text = "Kasir ATK & Fotokopi";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1240, 720);
        MinimumSize = new Size(1000, 600);
        // Layar kecil (mis. 1366x768): langsung penuhi layar agar kartu & tabel tidak sesak.
        var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        if (wa.Width < 1500 || wa.Height < 820) WindowState = FormWindowState.Maximized;
        KeyPreview = true;

        var sidebar = BuildSidebar();
        var content = BuildContent();
        Controls.Add(content);
        Controls.Add(sidebar);
        content.BringToFront();                  // Fill harus paling depan agar diatur terakhir

        KeyDown += (_, e) => { if (e.KeyCode == Keys.F1) { Open(new FrmKasir()); e.Handled = true; } };
        Shown += (_, _) => { RefreshDashboard(); Helpers.Perf.Mark("dashboard tampil"); };
    }

    // ------------------------------------------------------------------ sidebar

    private Panel BuildSidebar()
    {
        var side = new Panel { Dock = DockStyle.Left, Width = 236, BackColor = Theme.Sidebar, Tag = "ui" };

        var brand = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = Theme.Sidebar, Tag = "ui" };
        brand.Controls.Add(new Label
        {
            Text = "KASIR ATK", ForeColor = Color.White, Font = new Font(Theme.FontName, 15f, FontStyle.Bold), AutoSize = false,
            Dock = DockStyle.Top, Height = 40, Padding = new Padding(18, 12, 0, 0), UseMnemonic = false, Tag = "ui"
        });
        brand.Controls.Add(_lblStore);
        _lblStore.Padding = new Padding(18, 0, 0, 0);
        _lblStore.Dock = DockStyle.Top;
        brand.Controls.SetChildIndex(_lblStore, 0);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 32 * 2 + 40, BackColor = Theme.Sidebar, Tag = "ui" };
        var menu = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar, AutoScroll = true, Tag = "ui" };

        // footer: Pengaturan, Ganti pengguna, info pengguna
        var y = 0;
        void FootItem(string glyph, string text, EventHandler click, bool visible = true)
        {
            if (!visible) return;
            var n = new NavItem(glyph, text) { Dock = DockStyle.None, Location = new Point(0, y), Width = 236, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            n.Click += click;
            footer.Controls.Add(n);
            y += n.Height;
        }
        FootItem(Theme.Icons.Settings, "Pengaturan", (_, _) => OpenSettings(), _isOwner);
        FootItem(Theme.Icons.SwitchUser, "Ganti pengguna", (_, _) =>
        {
            AuthService.Logout();
            Program.RelogRequested = true;
            Close();
        });
        _lblUser.Dock = DockStyle.None;
        _lblUser.Location = new Point(0, footer.Height - 38);
        _lblUser.Size = new Size(236, 38);
        _lblUser.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        footer.Controls.Add(_lblUser);

        // menu utama (posisi manual agar bisa di-scroll di layar kecil)
        int my = 6;
        void Section(string title)
        {
            my += 4;
            menu.Controls.Add(new Label
            {
                Text = title, Location = new Point(0, my), Size = new Size(236, 20), Font = Theme.SmallBold, ForeColor = Theme.SidebarMuted,
                Padding = new Padding(18, 2, 0, 0), UseMnemonic = false, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Tag = "ui"
            });
            my += 20;
        }
        void Item(string glyph, string text, Action action, bool visible = true, bool active = false)
        {
            if (!visible) return;
            var n = new NavItem(glyph, text) { Dock = DockStyle.None, Location = new Point(0, my), Width = 236, Active = active, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            n.Click += (_, _) => action();
            menu.Controls.Add(n);
            my += n.Height;
        }

        Section("TRANSAKSI");
        Item(Theme.Icons.Cart, "Kasir  (F1)", () => Open(new FrmKasir()), true, true);
        Item(Theme.Icons.Order, "Pesanan", () => Open(new FrmPesanan()));
        Item(Theme.Icons.Receivable, "Piutang", () => Open(new FrmPiutang()));
        Item(Theme.Icons.Customer, "Pelanggan", () => Open(new FrmPelanggan()));
        Item(Theme.Icons.History, "Riwayat", () => Open(new FrmRiwayat()));
        Section("STOK & BARANG");
        Item(Theme.Icons.Product, "Barang", () => Open(new FrmBarang()));
        Item(Theme.Icons.Service, "Jasa & Tarif", () => Open(new FrmJasa()));
        Item(Theme.Icons.Purchase, "Pembelian", () => Open(new FrmPembelian()), _isOwner);
        Item(Theme.Icons.Opname, "Opname", () => Open(new FrmOpname()), _isOwner);
        Item(Theme.Icons.StockCard, "Kartu stok", () => Open(new FrmKartuStok()));
        Section("KEUANGAN");
        Item(Theme.Icons.Cash, "Kas harian", () => Open(new FrmKas()));
        Item(Theme.Icons.Expense, "Pengeluaran", () => Open(new FrmPengeluaran()));
        Item(Theme.Icons.Report, "Laporan & Excel", () => Open(new FrmLaporan()), _isOwner);

        side.Controls.Add(menu);
        side.Controls.Add(footer);
        side.Controls.Add(brand);
        menu.BringToFront();
        return side;
    }

    // ------------------------------------------------------------------ konten

    private Control BuildContent()
    {
        var root = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(24, 18, 24, 18), Tag = "ui" };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Theme.Bg, Tag = "ui" };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 108));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // header
        var head = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Tag = "ui" };
        var open = UiKit.MakeButton("Buka Kasir  (F1)", BtnKind.Primary, 44, new Font(Theme.FontName, 11f, FontStyle.Bold));
        open.Dock = DockStyle.Right; open.Width = 210;
        open.Click += (_, _) => Open(new FrmKasir());
        _lblHello.Location = new Point(0, 0);
        _lblDate.Location = new Point(2, 36);
        head.Controls.Add(_lblHello);
        head.Controls.Add(_lblDate);
        head.Controls.Add(open);
        layout.Controls.Add(head, 0, 0);

        // kartu angka
        var kpis = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = Theme.Bg, Tag = "ui" };
        for (int i = 0; i < 5; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        var cards = new[] { _kOmzet, _kTrx, _kPiutang, _kPesanan, _kKas };
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].Dock = DockStyle.Fill;
            cards[i].Margin = new Padding(0, 4, i == cards.Length - 1 ? 0 : 12, 8);
            kpis.Controls.Add(cards[i], i, 0);
        }
        layout.Controls.Add(kpis, 0, 1);

        // uang masuk hari ini per cara bayar (Tunai / Transfer / QRIS)
        var pay = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Bg, Tag = "ui" };
        for (int i = 0; i < 3; i++) pay.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        var payCards = new[] { _kTunai, _kTransfer, _kQris };
        for (int i = 0; i < payCards.Length; i++)
        {
            payCards[i].Dock = DockStyle.Fill;
            payCards[i].Margin = new Padding(0, 0, i == payCards.Length - 1 ? 0 : 12, 8);
            pay.Controls.Add(payCards[i], i, 0);
        }
        layout.Controls.Add(pay, 0, 2);

        // badan: tabel transaksi + peringatan
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Bg, Tag = "ui" };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        var left = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 12, 0), Padding = new Padding(1) };
        var leftHead = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Card, Padding = new Padding(16, 12, 0, 0), Tag = "ui" };
        leftHead.Controls.Add(_lblGridInfo);
        UiKit.StyleGrid(_grid, 38, 9.5f);
        AddCol("Jam", "Time", 70);
        AddCol("No. nota", "InvoiceNo", 170);
        AddCol("Pelanggan", "CustomerName", 150, true);
        AddCol("Total", "Total", 110, false, "N0", true);
        AddCol("Status", "Status", 90);
        UiKit.StyleGrid(_grid, 38, 9.5f);        // ulangi agar header kolom yang baru ditambah ikut disesuaikan
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
            if (_grid.Rows[e.RowIndex].DataBoundItem is RecentSale s && s.Status == "VOID")
                _grid.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Theme.TextMuted;
        };
        left.Controls.Add(_grid);
        left.Controls.Add(leftHead);
        _grid.BringToFront();

        var right = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0), Padding = new Padding(1) };
        var rightHead = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Card, Padding = new Padding(16, 12, 0, 0), Tag = "ui" };
        rightHead.Controls.Add(new Label { Text = "Perlu perhatian", AutoSize = true, Font = Theme.H2, ForeColor = Theme.Text, UseMnemonic = false, Tag = "ui" });
        _alerts.Padding = new Padding(12, 4, 12, 8);
        _alerts.SizeChanged += (_, _) =>
        {
            foreach (Control c in _alerts.Controls) c.Width = Math.Max(_alerts.ClientSize.Width - 28, 200);
        };
        right.Controls.Add(_alerts);
        right.Controls.Add(rightHead);
        _alerts.BringToFront();

        body.Controls.Add(left, 0, 0);
        body.Controls.Add(right, 1, 0);
        layout.Controls.Add(body, 0, 3);

        root.Controls.Add(layout);
        return root;
    }

    private void AddCol(string header, string prop, int width, bool fill = false, string? format = null, bool right = false)
    {
        var col = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = width, Name = prop };
        if (fill) col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        if (format != null) col.DefaultCellStyle.Format = format;
        if (right) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns.Add(col);
    }

    // ------------------------------------------------------------------ aksi

    private void OpenSettings()
    {
        using var f = new FrmPengaturan();
        f.ShowDialog(this);
        if (f.RestartRequested)
        {
            Program.SkipExitBackup = true;
            Application.Restart();
            Environment.Exit(0);
        }
        RefreshDashboard();
    }

    private void Open(Form f)
    {
        using (f) f.ShowDialog(this);
        RefreshDashboard();
    }

    // ------------------------------------------------------------------ data dashboard

    private void RefreshDashboard()
    {
        try { using (Helpers.Perf.Time("isi dashboard")) Fill(); }
        catch (Exception ex) { MessageBox.Show("Gagal memuat ringkasan:\n" + ex.Message, "Kasir ATK", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void Fill()
    {
        var user = AuthService.CurrentUser;
        var today = DateTime.Today;
        var a = today.ToString("yyyy-MM-dd") + " 00:00:00";
        var b = today.ToString("yyyy-MM-dd") + " 23:59:59";

        var perfQuery = Helpers.Perf.Time("dashboard: query nota & stok");
        var d = LoadToday(a, b);
        long count = d.Count, omzet = d.Omzet, lowCount = d.LowCount;
        var byMethod = d.ByMethod;
        string store = d.Store;
        List<string> lowNames = d.LowNames;
        List<RecentSale> recent = d.Recent;
        perfQuery?.Dispose();
        var perfRest = Helpers.Perf.Time("dashboard: piutang/kas/backup");
        var (recvCount, recvTotal) = ReceivableService.Summary();
        var (orderCount, orderOverdue) = OrderService.ActiveSummary();
        var shift = CashService.GetOpenShift();
        var reminder = BackupService.Reminder();
        perfRest?.Dispose();
        using var perfUi = Helpers.Perf.Time("dashboard: tampilan");

        // sapaan
        var hour = DateTime.Now.Hour;
        var greet = hour < 11 ? "Selamat pagi" : hour < 15 ? "Selamat siang" : hour < 18 ? "Selamat sore" : "Selamat malam";
        _lblHello.Text = $"{greet}, {user?.Name}";
        _lblDate.Text = today.ToString("dddd, d MMMM yyyy", new System.Globalization.CultureInfo("id-ID")) + "   •   " + (user?.IsOwner == true ? "Pemilik" : "Kasir");
        _lblUser.Text = $"{user?.Name}  ({(user?.IsOwner == true ? "Pemilik" : "Kasir")})";
        _lblStore.Text = store;

        // kartu
        _kOmzet.Set("OMZET HARI INI", "Rp " + omzet.ToString("N0", Id), $"{count} transaksi", Theme.Accent);
        _kTrx.Set("TRANSAKSI", count.ToString("N0", Id), count > 0 ? $"rata-rata Rp {omzet / count:N0}" : "belum ada", Theme.Info);
        _kPiutang.Set("PIUTANG", "Rp " + recvTotal.ToString("N0", Id), $"{recvCount} nota belum lunas", recvCount > 0 ? Theme.Warn : Theme.Accent,
                      recvCount > 0 ? Theme.Warn : null);
        _kPesanan.Set("PESANAN", orderCount.ToString("N0", Id), orderOverdue > 0 ? $"{orderOverdue} terlambat!" : "belum diambil",
                      orderOverdue > 0 ? Theme.Danger : Theme.Info, orderOverdue > 0 ? Theme.Danger : null);
        if (shift == null) _kKas.Set("KAS LACI", "Belum dibuka", "buka di Kas harian", Theme.Danger, Theme.Danger);
        else
        {
            var cb = CashService.Compute(shift.OpeningCash, shift.OpenedAt, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            _kKas.Set("KAS LACI", "Rp " + cb.Expected.ToString("N0", Id), "terbuka sejak " + shift.OpenedAt.Substring(11, 5), Theme.Accent);
        }

        // uang masuk per cara bayar (termasuk DP dan pelunasan piutang yang diterima hari ini)
        long tunai = byMethod.GetValueOrDefault("TUNAI"), transfer = byMethod.GetValueOrDefault("TRANSFER"), qris = byMethod.GetValueOrDefault("QRIS");
        long masuk = tunai + transfer + qris;
        string Share(long v) => masuk > 0 ? $"{v * 100 / masuk}% dari uang masuk" : "belum ada";
        _kTunai.Set("TUNAI HARI INI", "Rp " + tunai.ToString("N0", Id), Share(tunai), Theme.Accent);
        _kTransfer.Set("TRANSFER HARI INI", "Rp " + transfer.ToString("N0", Id), Share(transfer), Theme.Info);
        _kQris.Set("QRIS HARI INI", "Rp " + qris.ToString("N0", Id), Share(qris), Theme.Warn);

        // tabel
        _grid.DataSource = new BindingList<RecentSale>(recent);
        _lblGridInfo.Text = $"Transaksi hari ini ({recent.Count})";

        // peringatan
        _alerts.Controls.Clear();
        if (shift == null) AddAlert("Kas belum dibuka. Buka kas agar uang tunai tercatat.", Theme.Warn);
        if (orderOverdue > 0) AddAlert($"{orderOverdue} pesanan melewati tanggal janji.", Theme.Danger);
        if (lowCount > 0) AddAlert($"Stok menipis ({lowCount}): " + string.Join(", ", lowNames) + (lowCount > lowNames.Count ? ", ..." : ""), Theme.Warn);
        if (reminder != null) AddAlert(reminder, Theme.Danger);
        if (recvCount > 0) AddAlert($"Piutang pelanggan Rp {recvTotal:N0} ({recvCount} nota).", Theme.Info);
        if (_alerts.Controls.Count == 0) AddAlert("Semua aman. Tidak ada yang perlu ditangani.", Theme.Accent);
    }

    private static readonly System.Globalization.CultureInfo Id = new("id-ID");

    private sealed record TodayData(string Store, long Count, long Omzet, Dictionary<string, long> ByMethod,
                                    long LowCount, List<string> LowNames, List<RecentSale> Recent);

    private static TodayData LoadToday(string a, string b)
    {
        using var conn = Database.Open();
        var store = conn.ExecuteScalar<string?>("SELECT value FROM settings WHERE key = 'store_name'") ?? "";
        var row = conn.QuerySingle(
            "SELECT COUNT(*) AS n, IFNULL(SUM(total), 0) AS t FROM sales WHERE status = 'SELESAI' AND sale_date >= @a AND sale_date <= @b", new { a, b });
        var byMethod = new Dictionary<string, long>();
        foreach (var pm in conn.Query(Services.ReportService.SqlPaymentsByMethod, new { a, b }))
            byMethod[(string)pm.method] = (long)pm.total;
        var lowCount = conn.ExecuteScalar<long>("SELECT COUNT(*) FROM products WHERE is_active = 1 AND min_stock > 0 AND stock <= min_stock");
        var lowNames = conn.Query<string>(
            "SELECT name FROM products WHERE is_active = 1 AND min_stock > 0 AND stock <= min_stock ORDER BY stock - min_stock LIMIT 4").ToList();
        var recent = conn.Query<RecentSale>(@"
            SELECT substr(s.sale_date, 12, 5) AS time, s.invoice_no, c.name AS customer_name, s.total, s.status
            FROM sales s LEFT JOIN customers c ON c.id = s.customer_id
            WHERE s.sale_date >= @a AND s.sale_date <= @b ORDER BY s.id DESC LIMIT 50", new { a, b }).ToList();
        return new TodayData(store, (long)row.n, (long)row.t, byMethod, lowCount, lowNames, recent);
    }

    /// <summary>
    /// Dipanggil di latar belakang selama layar login terbuka: menyiapkan pustaka database (Dapper, SQLite) dan
    /// menjalankan query dashboard + pencarian barang sekali, supaya dashboard dan scan pertama langsung cepat.
    /// Hanya membaca; kegagalan diabaikan.
    /// </summary>
    public static void WarmUp()
    {
        try
        {
            var day = DateTime.Today.ToString("yyyy-MM-dd");
            LoadToday(day + " 00:00:00", day + " 23:59:59");
            ReceivableService.Summary();
            OrderService.ActiveSummary();
            CashService.GetOpenShift();
            ProductService.FindExact("-");
            ProductService.Search("-", false);
        }
        catch { /* hanya pemanasan */ }
    }

    private void AddAlert(string text, Color color)
    {
        var row = new Panel { Width = Math.Max(_alerts.ClientSize.Width - 28, 200), Height = 60, Margin = new Padding(0, 0, 0, 8), BackColor = Theme.Bg, Tag = "ui" };
        row.Controls.Add(new Label
        {
            Text = text, Dock = DockStyle.Fill, Padding = new Padding(14, 6, 8, 6), ForeColor = Theme.Text, Font = Theme.Body,
            TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, Tag = "ui"
        });
        row.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 5, BackColor = color, Tag = "ui" });
        _alerts.Controls.Add(row);
    }
}
