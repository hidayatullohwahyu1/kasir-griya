namespace KasirATK.UI;

/// <summary>
/// Scrollbar vertikal buatan sendiri untuk DataGridView: lebar, ada tombol panah atas/bawah,
/// jempol geser, dan warnanya mengikuti tema. Muncul otomatis hanya bila baris lebih banyak dari yang muat.
/// Dipasang lewat <see cref="Attach"/> (dipanggil oleh UiKit.StyleGrid untuk tabel ber-Dock Fill).
/// </summary>
public sealed class GridScrollBar : Control
{
    private readonly DataGridView _g;
    private readonly System.Windows.Forms.Timer _poll = new() { Interval = 120 };
    private readonly System.Windows.Forms.Timer _repeat = new() { Interval = 70 };
    private int _holdDir;
    private bool _dragging;
    private int _dragOffset;
    private int _hover;                         // 1 = panah atas, 2 = panah bawah, 3 = jempol
    private int _lastFirst = -2, _lastPage = -2, _lastTotal = -2;

    private int BtnSize => (int)(18 * DeviceDpi / 96f);

    private GridScrollBar(DataGridView g)
    {
        _g = g;
        Tag = "ui";
        Dock = DockStyle.Right;
        Width = (int)(18 * DeviceDpi / 96f);
        TabStop = false;
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
        Visible = false;

        _poll.Tick += (_, _) => Sync();
        _repeat.Tick += (_, _) => { _repeat.Interval = 50; ScrollRows(_holdDir); };
        g.RowsAdded += (_, _) => Sync();
        g.RowsRemoved += (_, _) => Sync();
        g.SizeChanged += (_, _) => Sync();
        g.DataBindingComplete += (_, _) => Sync();
        g.Scroll += (_, _) => Sync();
        g.SelectionChanged += (_, _) => Sync();
        g.VisibleChanged += (_, _) => { if (g.Visible) _poll.Start(); else _poll.Stop(); Sync(); };
        g.MouseWheel += (_, e) =>
        {
            if (e is HandledMouseEventArgs h) h.Handled = true;       // cegah gulir ganda dari bawaan
            ScrollRows(e.Delta > 0 ? -3 : 3);
        };
        Disposed += (_, _) => { _poll.Dispose(); _repeat.Dispose(); };
        _poll.Start();
    }

    /// <summary>Pasang scrollbar di samping tabel. Hanya untuk tabel Dock Fill di Panel/Form biasa.</summary>
    public static void Attach(DataGridView g)
    {
        if (g.Dock != DockStyle.Fill) return;
        // Ditunda sebentar: kumpulan Controls milik induk tidak boleh diubah saat tabel sedang ditata/ditambahkan.
        var t = new System.Windows.Forms.Timer { Interval = 1 };
        t.Tick += (_, _) =>
        {
            t.Stop(); t.Dispose();
            if (g.IsDisposed) return;
            if (g.Parent == null) { g.ParentChanged += OnParent; return; }
            Install(g);
        };
        t.Start();
    }

    private static void OnParent(object? sender, EventArgs e)
    {
        var g = (DataGridView)sender!;
        if (g.Parent == null) return;
        g.ParentChanged -= OnParent;
        Attach(g);
    }

    private static void Install(DataGridView g)
    {
        var parent = g.Parent!;
        if (parent is TableLayoutPanel or FlowLayoutPanel) return;                // tata letak ini tidak mendukung Dock samping
        foreach (Control c in parent.Controls) if (c is GridScrollBar sb && sb._g == g) return;

        g.ScrollBars = ScrollBars.Horizontal;                                    // vertikal diganti buatan sendiri
        var bar = new GridScrollBar(g);
        parent.Controls.Add(bar);
        g.BringToFront();                                                         // Fill diproses paling akhir saat Dock
        parent.Controls.SetChildIndex(bar, 1);                                    // tepat di belakang tabel: ikut mengisi sisa ruang, di bawah toolbar atas
    }

    // ------------------------------------------------------------------ hitungan

    private (int total, int page, int first, int maxFirst) State()
    {
        int total = _g.RowCount;
        int page = Math.Max(1, _g.DisplayedRowCount(false));
        int first = _g.FirstDisplayedScrollingRowIndex;
        if (first < 0) first = 0;
        return (total, page, first, Math.Max(0, total - page));
    }

    private void Sync()
    {
        if (IsDisposed) return;
        var (total, page, first, _) = State();
        bool need = total > page && _g.Visible;
        if (Visible != need) Visible = need;
        if (first == _lastFirst && page == _lastPage && total == _lastTotal) return;
        _lastFirst = first; _lastPage = page; _lastTotal = total;
        Invalidate();
    }

    private void ScrollRows(int delta)
    {
        var (total, _, first, maxFirst) = State();
        if (total == 0) return;
        int target = Math.Min(Math.Max(first + delta, 0), maxFirst);
        SetFirst(target);
    }

    private void SetFirst(int row)
    {
        try { if (row >= 0 && row < _g.RowCount) _g.FirstDisplayedScrollingRowIndex = row; }
        catch { /* baris tersembunyi/frozen: abaikan */ }
        Sync();
        Invalidate();
    }

    private Rectangle Thumb()
    {
        var (total, page, first, maxFirst) = State();
        int btn = BtnSize;
        int track = Math.Max(1, Height - 2 * btn);
        int len = Math.Max((int)(28 * DeviceDpi / 96f), (int)((long)track * page / Math.Max(1, total)));
        len = Math.Min(len, track);
        int top = btn + (maxFirst == 0 ? 0 : (int)((long)(track - len) * first / maxFirst));
        return new Rectangle(2, top, Width - 4, len);
    }

    // ------------------------------------------------------------------ gambar

    protected override void OnPaint(PaintEventArgs e)
    {
        var gr = e.Graphics;
        gr.Clear(Theme.HeaderBg);
        int btn = BtnSize;
        using (var line = new Pen(Theme.Border)) gr.DrawLine(line, 0, 0, 0, Height);

        DrawArrow(gr, new Rectangle(0, 0, Width, btn), true, _hover == 1);
        DrawArrow(gr, new Rectangle(0, Height - btn, Width, btn), false, _hover == 2);

        var t = Thumb();
        using var br = new SolidBrush(_dragging || _hover == 3 ? Theme.Accent : Theme.BorderStrong);
        gr.FillRectangle(br, t);
    }

    private static void DrawArrow(Graphics gr, Rectangle r, bool up, bool hot)
    {
        int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, s = Math.Max(3, r.Width / 5);
        var pts = up
            ? new[] { new Point(cx - s, cy + s / 2), new Point(cx + s, cy + s / 2), new Point(cx, cy - s / 2 - 1) }
            : new[] { new Point(cx - s, cy - s / 2), new Point(cx + s, cy - s / 2), new Point(cx, cy + s / 2 + 1) };
        using var br = new SolidBrush(hot ? Theme.Accent : Theme.TextMuted);
        gr.FillPolygon(br, pts);
    }

    // ------------------------------------------------------------------ mouse

    private int HitTest(Point p)
    {
        int btn = BtnSize;
        if (p.Y < btn) return 1;
        if (p.Y >= Height - btn) return 2;
        return Thumb().Contains(p) ? 3 : 0;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        switch (HitTest(e.Location))
        {
            case 1: _holdDir = -1; ScrollRows(-1); _repeat.Interval = 350; _repeat.Start(); break;
            case 2: _holdDir = 1; ScrollRows(1); _repeat.Interval = 350; _repeat.Start(); break;
            case 3: _dragging = true; _dragOffset = e.Y - Thumb().Top; Capture = true; break;
            default:
                var (_, page, _, _) = State();
                ScrollRows(e.Y < Thumb().Top ? -page : page);
                break;
        }
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
        {
            var (_, _, _, maxFirst) = State();
            int btn = BtnSize, track = Math.Max(1, Height - 2 * btn), len = Thumb().Height;
            int room = Math.Max(1, track - len);
            int y = Math.Min(Math.Max(e.Y - _dragOffset - btn, 0), room);
            SetFirst((int)((long)y * maxFirst / room));
            return;
        }
        int h = HitTest(e.Location);
        if (h != _hover) { _hover = h; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _repeat.Stop();
        _dragging = false;
        Capture = false;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover != 0 && !_dragging) { _hover = 0; Invalidate(); }
    }
}
