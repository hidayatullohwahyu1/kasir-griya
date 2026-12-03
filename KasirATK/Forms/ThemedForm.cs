using System.Runtime.InteropServices;
using KasirATK.UI;

namespace KasirATK.Forms;

/// <summary>
/// Dasar semua form: otomatis memakai tema (warna, tombol datar, tabel modern).
/// Form utama dan Kasir menimpa Frameless => true untuk title bar kustom tanpa border bawaan Windows.
/// </summary>
public class ThemedForm : Form
{
    protected virtual bool Frameless => false;
    protected virtual bool ShowMinimize => true;
    protected virtual bool ShowMaximize => true;

    /// <summary>Ikon aplikasi (tertanam di KasirATK.exe lewat ApplicationIcon).</summary>
    private static readonly Icon? AppIcon = LoadAppIcon();
    private static Icon? LoadAppIcon()
    {
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { return null; }
    }

    private const int WM_NCHITTEST = 0x84;
    private const int Grip = 7;

    public ThemedForm()
    {
        DoubleBuffered = true;
        // Semua ukuran di kode ditulis untuk skala 100% (96 DPI). Dengan ini WinForms memperbesar kotak, tombol,
        // dan jarak sesuai skala Windows (125%, 150%) sehingga ikut membesar bersama hurufnya dan teks tidak terpotong.
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        if (AppIcon != null) Icon = AppIcon;     // ikon "Rp" di title bar & taskbar
        if (Frameless)
        {
            FormBorderStyle = FormBorderStyle.None;
            MaximizedBounds = Screen.PrimaryScreen?.WorkingArea ?? Rectangle.Empty;   // agar tidak menutupi taskbar
        }
    }

    /// <summary>Maksimalkan / pulihkan tanpa menutupi taskbar.</summary>
    public void ToggleMaximize()
    {
        MaximizedBounds = Screen.FromControl(this).WorkingArea;
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            if (Frameless) cp.Style |= 0x20000;      // WS_MINIMIZEBOX: animasi minimize dari taskbar tetap bekerja
            return cp;
        }
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Tema gelap: judul jendela bawaan Windows ikut gelap (Windows 10 1809 ke atas; di versi lama diabaikan).</summary>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!Theme.IsDark || Frameless) return;
        try
        {
            int on = 1;
            DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
            DwmSetWindowAttribute(Handle, 19, ref on, sizeof(int));
        }
        catch { /* tidak kritis */ }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // Jaga-jaga: jendela tanpa border yang dimaksimalkan tidak boleh lebih tinggi dari area kerja (bagian bawah bisa terpotong).
        if (Frameless && WindowState == FormWindowState.Maximized)
        {
            var wa = Screen.FromControl(this).WorkingArea;
            if (Height > wa.Height + 2 || Width > wa.Width + 2)
            {
                WindowState = FormWindowState.Normal;
                Bounds = wa;
            }
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        UiKit.Apply(this);
        FitToScreen();
        if (Frameless)
        {
            var bar = new TitleBar(this, Text, ShowMinimize, ShowMaximize);
            Controls.Add(bar);
            bar.SendToBack();                        // paling belakang = diatur paling dulu = paling atas
        }
    }

    /// <summary>
    /// Jendela yang lebih besar dari layar (mis. dialog 640 px di layar 768 px dengan taskbar, atau skala 125%)
    /// dikecilkan agar muat dan diletakkan di tengah, sehingga tombol Simpan/OK di bawah tidak hilang.
    /// </summary>
    private void FitToScreen()
    {
        if (WindowState != FormWindowState.Normal) return;
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        if (MinimumSize.Width > wa.Width || MinimumSize.Height > wa.Height)
            MinimumSize = new Size(Math.Min(MinimumSize.Width, wa.Width), Math.Min(MinimumSize.Height, wa.Height));
        if (Width <= wa.Width && Height <= wa.Height) return;
        Size = new Size(Math.Min(Width, wa.Width), Math.Min(Height, wa.Height));
        Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
        // Isi yang tidak muat tetap bisa dicapai dengan scroll (dialog berukuran tetap tidak ikut menata ulang isinya).
        if (!Frameless) AutoScroll = true;
    }

    // Tepi jendela tanpa border tetap bisa ditarik untuk mengubah ukuran.
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (!Frameless || m.Msg != WM_NCHITTEST || WindowState != FormWindowState.Normal || (int)m.Result != 1) return;

        long lp = m.LParam.ToInt64();
        var p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
        bool left = p.X <= Grip, right = p.X >= ClientSize.Width - Grip;
        bool top = p.Y <= Grip, bottom = p.Y >= ClientSize.Height - Grip;

        if (top && left) m.Result = (IntPtr)13;            // HTTOPLEFT
        else if (top && right) m.Result = (IntPtr)14;      // HTTOPRIGHT
        else if (bottom && left) m.Result = (IntPtr)16;    // HTBOTTOMLEFT
        else if (bottom && right) m.Result = (IntPtr)17;   // HTBOTTOMRIGHT
        else if (left) m.Result = (IntPtr)10;              // HTLEFT
        else if (right) m.Result = (IntPtr)11;             // HTRIGHT
        else if (top) m.Result = (IntPtr)12;               // HTTOP
        else if (bottom) m.Result = (IntPtr)15;            // HTBOTTOM
    }
}
