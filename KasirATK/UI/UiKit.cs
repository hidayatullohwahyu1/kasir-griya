using System.Runtime.InteropServices;

namespace KasirATK.UI;

public enum BtnKind { Primary, Secondary, Danger }

/// <summary>Pembuat dan penata kontrol bergaya modern memakai kontrol WinForms standar.</summary>
public static class UiKit
{
    // ------------------------------------------------------------------ tombol

    public static void StyleButton(Button b, BtnKind kind)
    {
        b.Tag = "ui";
        b.UseVisualStyleBackColor = false;
        b.FlatStyle = FlatStyle.Flat;
        b.Cursor = Cursors.Hand;
        b.FlatAppearance.BorderSize = kind == BtnKind.Primary ? 0 : 1;
        switch (kind)
        {
            case BtnKind.Primary:
                b.BackColor = Theme.Accent; b.ForeColor = Color.White;
                b.FlatAppearance.MouseOverBackColor = Theme.AccentDark;
                b.FlatAppearance.MouseDownBackColor = Theme.AccentDark;
                break;
            case BtnKind.Danger:
                b.BackColor = Theme.Card; b.ForeColor = Theme.Danger;
                b.FlatAppearance.BorderColor = Theme.Danger;
                b.FlatAppearance.MouseOverBackColor = Theme.DangerSoft;
                b.FlatAppearance.MouseDownBackColor = Theme.DangerSoft;
                break;
            default:
                b.BackColor = Theme.Card; b.ForeColor = Theme.Text;
                b.FlatAppearance.BorderColor = Theme.BorderStrong;
                b.FlatAppearance.MouseOverBackColor = Theme.Bg;
                b.FlatAppearance.MouseDownBackColor = Theme.Border;
                break;
        }
    }

    public static Button MakeButton(string text, BtnKind kind, int height = 40, Font? font = null)
    {
        var b = new Button { Text = text, Height = height, Font = font ?? Theme.BodyBold, TabStop = false };
        StyleButton(b, kind);
        return b;
    }

    // ------------------------------------------------------------------ tabel

    public static void StyleGrid(DataGridView g, int rowHeight = 38, float fontSize = 9.5f)
    {
        g.Tag = "ui";
        g.BorderStyle = BorderStyle.None;
        g.BackgroundColor = Theme.Card;
        g.GridColor = Theme.Border;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;     // hanya garis tipis antar baris
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.EnableHeadersVisualStyles = false;                                 // wajib agar warna header kita dipakai
        g.RowHeadersVisible = false;
        g.AllowUserToResizeRows = false;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = rowHeight + 6;

        var hs = g.ColumnHeadersDefaultCellStyle;
        hs.BackColor = Theme.HeaderBg; hs.ForeColor = Theme.TextMuted;
        hs.SelectionBackColor = Theme.HeaderBg; hs.SelectionForeColor = Theme.TextMuted;   // tidak biru saat dipilih
        hs.Font = new Font(Theme.FontName, 8.75f, FontStyle.Bold);
        hs.Padding = new Padding(10, 0, 10, 0);

        var ds = g.DefaultCellStyle;
        ds.BackColor = Theme.Card; ds.ForeColor = Theme.Text;
        ds.SelectionBackColor = Theme.RowSelected; ds.SelectionForeColor = Theme.Text;
        ds.Padding = new Padding(10, 0, 10, 0);
        ds.Font = new Font(Theme.FontName, fontSize);

        var alt = g.AlternatingRowsDefaultCellStyle;
        alt.BackColor = Theme.GridAlt; alt.SelectionBackColor = Theme.RowSelected; alt.SelectionForeColor = Theme.Text;

        g.RowTemplate.Height = rowHeight;
        foreach (DataGridViewRow r in g.Rows) r.Height = rowHeight;
        g.DataBindingComplete += (_, _) => { foreach (DataGridViewRow r in g.Rows) r.Height = rowHeight; };

        // Kolom: padding sel 10px kiri-kanan memakan ruang, jadi lebarkan kolom tetap; kolom terakhir mengisi sisa lebar.
        bool anyFill = g.AutoSizeColumnsMode != DataGridViewAutoSizeColumnsMode.None;
        foreach (DataGridViewColumn c in g.Columns)
        {
            if (c.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill) anyFill = true;
            else if (c.AutoSizeMode == DataGridViewAutoSizeColumnMode.NotSet && c.Visible && c.Width < 400) c.Width += 14;
        }
        if (!anyFill && g.Columns.Count > 0)
            g.Columns[g.Columns.Count - 1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

        // Header angka rata kanan sama seperti isinya.
        foreach (DataGridViewColumn c in g.Columns)
            c.HeaderCell.Style.Alignment = c.DefaultCellStyle.Alignment == DataGridViewContentAlignment.NotSet
                ? DataGridViewContentAlignment.MiddleLeft : c.DefaultCellStyle.Alignment;

        // Scrollbar vertikal lebar dengan tombol panah (yang bawaan Windows terlalu tipis / mudah tak terlihat).
        GridScrollBar.Attach(g);
    }

    // ------------------------------------------------------------------ penerapan otomatis ke form biasa

    /// <summary>Menata semua kontrol standar di dalam form: tombol, tabel, label, combo, textbox.</summary>
    public static void Apply(Form form)
    {
        form.BackColor = Theme.Bg;
        form.Font = Theme.Body;
        Walk(form, form);
    }

    private static void Walk(Control parent, Form form)
    {
        foreach (Control c in parent.Controls)
        {
            Style(c, form);
            Walk(c, form);
        }
    }

    private static void Style(Control c, Form form)
    {
        if (c.Tag as string == "ui") return;
        switch (c)
        {
            case Button b:
                var t = b.Text ?? "";
                var kind = t.Contains("VOID") || t.StartsWith("Batalkan") || t.StartsWith("Hapus") ? BtnKind.Danger
                         : ReferenceEquals(form.AcceptButton, b) ? BtnKind.Primary : BtnKind.Secondary;
                StyleButton(b, kind);
                if (b.Dock == DockStyle.None && b.AutoSize) b.MinimumSize = new Size(0, 34);
                break;
            case DataGridView g:
                StyleGrid(g);
                break;
            case Label l:
                l.UseMnemonic = false;                       // supaya "&" dari data (mis. "ATK & Fotokopi") tampil apa adanya
                if (l.ForeColor == SystemColors.ControlText) l.ForeColor = Theme.Text;
                break;
            case ComboBox cb:
                cb.FlatStyle = FlatStyle.Flat;
                cb.BackColor = Theme.InputBg; cb.ForeColor = Theme.Text;
                break;
            case TextBox tb:
                tb.BorderStyle = BorderStyle.FixedSingle;
                if (tb.BackColor == SystemColors.Window) tb.BackColor = Theme.InputBg;
                if (tb.ForeColor == SystemColors.WindowText) tb.ForeColor = Theme.Text;
                break;
            case CheckBox or RadioButton:
                if (c.ForeColor == SystemColors.ControlText) c.ForeColor = Theme.Text;
                break;
            case GroupBox:
                if (c.ForeColor == SystemColors.ControlText) c.ForeColor = Theme.Text;
                break;
            case TabPage tp:
                tp.UseVisualStyleBackColor = false; tp.BackColor = Theme.Bg;
                break;
            case SplitContainer sc:
                sc.BackColor = Theme.Border;
                break;
            case FlowLayoutPanel or Panel or TableLayoutPanel:
                if (c.BackColor == Color.WhiteSmoke) c.BackColor = Theme.Card;
                break;
        }
    }

    // ------------------------------------------------------------------ win32 untuk geser jendela tanpa border
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    public static void DragWindow(Form form)
    {
        ReleaseCapture();
        SendMessage(form.Handle, 0xA1 /*WM_NCLBUTTONDOWN*/, 2 /*HTCAPTION*/, 0);
    }
}

// ====================================================================== kartu dengan garis tipis
public class CardPanel : Panel
{
    public CardPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Card;
        Padding = new Padding(16);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

// ====================================================================== kartu angka ringkasan (dashboard)
public class KpiCard : CardPanel
{
    private string _title = "", _value = "", _caption = "";
    private Color _accent = Theme.Accent, _captionColor = Theme.TextMuted;

    public KpiCard() { Padding = new Padding(18, 14, 12, 12); MinimumSize = new Size(120, 96); }

    public void Set(string title, string value, string caption, Color accent, Color? captionColor = null)
    {
        _title = title; _value = value; _caption = caption; _accent = accent; _captionColor = captionColor ?? Theme.TextMuted;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var b = new SolidBrush(_accent)) e.Graphics.FillRectangle(b, 0, 0, 5, Height);
        var flags = TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        int x = 20, w = Width - 28;
        bool compact = Height < 96;                         // kartu pendek (mis. baris Tunai/Transfer/QRIS)
        int yTitle = compact ? 9 : 14, yValue = compact ? 27 : 34, yCaption = compact ? Height - 24 : Height - 28;
        TextRenderer.DrawText(e.Graphics, _title, Theme.SmallBold, new Rectangle(x, yTitle, w, 18), Theme.TextMuted, flags);
        TextRenderer.DrawText(e.Graphics, _value, Theme.Kpi, new Rectangle(x, yValue, w, 34), Theme.Text, flags);
        TextRenderer.DrawText(e.Graphics, _caption, Theme.Small, new Rectangle(x, yCaption, w, 18), _captionColor, flags);
    }
}

// ====================================================================== item menu sidebar
public class NavItem : Control
{
    private bool _hover;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Glyph { get; set; } = "";
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Active { get; set; }

    public NavItem(string glyph, string text)
    {
        Glyph = glyph; Text = text;
        Height = 32; Dock = DockStyle.Top;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var back = Active || _hover ? Theme.SidebarHover : Theme.Sidebar;
        g.Clear(back);
        if (Active) using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, 4, 4, Height - 8);

        var fore = Active ? Color.White : (_hover ? Color.White : Theme.SidebarText);
        TextRenderer.DrawText(g, Glyph, Theme.Icon, new Rectangle(16, 0, 28, Height), Active ? Theme.Accent : fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, Text, Theme.Body, new Rectangle(52, 0, Width - 56, Height), fore,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

// ====================================================================== tombol ikon kecil (title bar)
public class GlyphButton : Control
{
    private static readonly Font IconSmall = new(Theme.IconFontName, 9f);
    private bool _hover;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Glyph { get; set; } = "";
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color HoverColor { get; set; } = Theme.SidebarHover;

    public GlyphButton(string glyph)
    {
        Glyph = glyph; Width = 46; Dock = DockStyle.Right; Cursor = Cursors.Default; DoubleBuffered = true; TabStop = false;
        SetStyle(ControlStyles.Selectable, false);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(_hover ? HoverColor : Theme.TitleBar);
        TextRenderer.DrawText(e.Graphics, Glyph, IconSmall, ClientRectangle, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

// ====================================================================== title bar kustom
public class TitleBar : Panel
{
    private readonly KasirATK.Forms.ThemedForm _form;
    private readonly Label _lbl = new()
    {
        Dock = DockStyle.Fill, ForeColor = Color.White, Font = new Font(Theme.FontName, 9.5f, FontStyle.Bold),
        TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14, 0, 0, 0), UseMnemonic = false
    };
    private readonly GlyphButton? _max;

    public TitleBar(KasirATK.Forms.ThemedForm form, string title, bool showMin, bool showMax)
    {
        _form = form;
        Dock = DockStyle.Top; Height = 38; BackColor = Theme.TitleBar; Tag = "ui";
        _lbl.Text = title;

        var close = new GlyphButton(Theme.Icons.Close) { HoverColor = Theme.Danger };
        close.Click += (_, _) => _form.Close();
        if (showMax)
        {
            _max = new GlyphButton(Theme.Icons.Maximize);
            _max.Click += (_, _) => ToggleMax();
        }
        GlyphButton? min = null;
        if (showMin)
        {
            min = new GlyphButton(Theme.Icons.Minimize);
            min.Click += (_, _) => _form.WindowState = FormWindowState.Minimized;
        }

        // Urutan Add penting: label (Fill) dulu, lalu min, max, close. Yang ditambahkan terakhir menempel paling kanan.
        Controls.Add(_lbl);
        if (min != null) Controls.Add(min);
        if (_max != null) Controls.Add(_max);
        Controls.Add(close);

        foreach (Control c in new Control[] { this, _lbl })
        {
            c.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left && e.Clicks == 1) UiKit.DragWindow(_form); };
            c.DoubleClick += (_, _) => { if (showMax) ToggleMax(); };
        }
        _form.TextChanged += (_, _) => _lbl.Text = _form.Text;
        _form.SizeChanged += (_, _) => { if (_max != null) { _max.Glyph = _form.WindowState == FormWindowState.Maximized ? Theme.Icons.Restore : Theme.Icons.Maximize; _max.Invalidate(); } };
    }

    private void ToggleMax()
    {
        _form.ToggleMaximize();
    }
}
