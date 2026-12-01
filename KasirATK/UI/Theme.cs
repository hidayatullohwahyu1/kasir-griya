namespace KasirATK.UI;

/// <summary>
/// Satu-satunya tempat warna, huruf, dan ikon aplikasi. Ingin ganti tema (mis. aksen biru)?
/// Ubah nilai di sini saja; semua layar ikut berubah.
/// </summary>
public static class Theme
{
    private static Color H(string hex) => ColorTranslator.FromHtml(hex);

    /// <summary>True bila tema gelap aktif. Diatur sekali saat program mulai lewat <see cref="Use"/>.</summary>
    public static bool IsDark { get; private set; }

    private static Color P(string light, string dark) => H(IsDark ? dark : light);

    // Sidebar / title bar
    public static Color TitleBar = H("#0B1220");
    public static Color Sidebar = H("#0F172A");
    public static Color SidebarHover = H("#1E293B");
    public static Color SidebarText = H("#CBD5E1");
    public static Color SidebarMuted = H("#64748B");

    // Area kerja
    public static Color Bg = H("#F1F5F9");
    public static Color Card = Color.White;
    public static Color InputBg = Color.White;
    public static Color Border = H("#E2E8F0");
    public static Color BorderStrong = H("#CBD5E1");
    public static Color HeaderBg = H("#F8FAFC");
    public static Color GridAlt = H("#F8FAFC");
    public static Color RowSelected = H("#D1FAE5");

    // Teks
    public static Color Text = H("#0F172A");
    public static Color TextMuted = H("#64748B");
    public static Color Disabled = H("#6B7280");

    // Aksen (hijau emerald). Untuk aksen biru: Accent = #2563EB, AccentDark = #1D4ED8, AccentSoft = #DBEAFE
    public static Color Accent = H("#10B981");
    public static Color AccentDark = H("#059669");
    public static Color AccentSoft = H("#D1FAE5");
    public static Color Danger = H("#EF4444");
    public static Color DangerSoft = H("#FEE2E2");
    public static Color Warn = H("#F59E0B");
    public static Color WarnSoft = H("#FEF3C7");
    public static Color WarnInk = H("#92400E");
    public static Color Info = H("#3B82F6");

    // Teks status dan warna baris tabel
    public static Color Error = H("#B91C1C");
    public static Color Ok = H("#047857");
    public static Color WarnText = H("#B45309");
    public static Color RowBad = H("#FEE2E2");
    public static Color RowGood = H("#ECFDF5");
    public static Color RowWarn = H("#FEF9C3");
    public static Color Editable = H("#FEF9C3");

    /// <summary>Pilih tema. Panggil SEBELUM membuat form apa pun (di Program.Main).</summary>
    public static void Use(bool dark)
    {
        IsDark = dark;
        TitleBar = P("#0B1220", "#01040F");
        Sidebar = P("#0F172A", "#020617");
        SidebarHover = P("#1E293B", "#1E293B");
        SidebarText = P("#CBD5E1", "#CBD5E1");
        SidebarMuted = P("#64748B", "#64748B");

        Bg = P("#F1F5F9", "#0F172A");
        Card = P("#FFFFFF", "#1E293B");
        InputBg = P("#FFFFFF", "#0F172A");
        Border = P("#E2E8F0", "#334155");
        BorderStrong = P("#CBD5E1", "#475569");
        HeaderBg = P("#F8FAFC", "#18233A");
        GridAlt = P("#F8FAFC", "#1A2538");
        RowSelected = P("#D1FAE5", "#065F46");

        Text = P("#0F172A", "#E2E8F0");
        TextMuted = P("#64748B", "#94A3B8");
        Disabled = P("#6B7280", "#64748B");

        Accent = P("#10B981", "#10B981");
        AccentDark = P("#059669", "#059669");
        AccentSoft = P("#D1FAE5", "#064E3B");
        Danger = P("#EF4444", "#F87171");
        DangerSoft = P("#FEE2E2", "#4C1D1D");
        Warn = P("#F59E0B", "#FBBF24");
        WarnSoft = P("#FEF3C7", "#422006");
        WarnInk = P("#92400E", "#FDE68A");
        Info = P("#3B82F6", "#60A5FA");

        Error = P("#B91C1C", "#F87171");
        Ok = P("#047857", "#34D399");
        WarnText = P("#B45309", "#FBBF24");
        RowBad = P("#FEE2E2", "#4C1D1D");
        RowGood = P("#ECFDF5", "#12372A");
        RowWarn = P("#FEF9C3", "#3B3512");
        Editable = P("#FEF9C3", "#3B3512");
    }

    // Huruf
    public const string FontName = "Segoe UI";
    public const string IconFontName = "Segoe MDL2 Assets";
    public static readonly Font Body = new(FontName, 9.5f);
    public static readonly Font BodyBold = new(FontName, 9.5f, FontStyle.Bold);
    public static readonly Font Small = new(FontName, 8.5f);
    public static readonly Font SmallBold = new(FontName, 8.5f, FontStyle.Bold);
    public static readonly Font H1 = new(FontName, 18f, FontStyle.Bold);
    public static readonly Font H2 = new(FontName, 12f, FontStyle.Bold);
    public static readonly Font Kpi = new(FontName, 18f, FontStyle.Bold);
    public static readonly Font Total = new(FontName, 34f, FontStyle.Bold);
    public static readonly Font Icon = new(IconFontName, 11f);

    /// <summary>Kode ikon Segoe MDL2 Assets (bawaan Windows 10/11). Kotak kosong? Ganti kodenya di sini.</summary>
    public static class Icons
    {
        public const string Home = "";
        public const string Cart = "";
        public const string Order = "";
        public const string Receivable = "";
        public const string History = "";
        public const string Product = "";
        public const string Service = "";
        public const string Purchase = "";
        public const string Opname = "";
        public const string StockCard = "";
        public const string Cash = "";
        public const string Expense = "";
        public const string Customer = "";
        public const string Report = "";
        public const string Backup = "";
        public const string Settings = "";
        public const string SwitchUser = "";
        public const string Search = "";
        public const string Minimize = "";
        public const string Maximize = "";
        public const string Restore = "";
        public const string Close = "";
    }
}
