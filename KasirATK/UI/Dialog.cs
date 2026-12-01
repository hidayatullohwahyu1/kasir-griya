using KasirATK.Forms;

namespace KasirATK.UI;

public enum DialogKind { Info, Warning, Error, Question, Danger }

/// <summary>
/// Pengganti MessageBox yang bertema dan keyboard-first:
/// Y = Ya, T / Esc = Tidak, Enter = tombol yang sedang aktif (disorot hijau/merah).
/// Untuk tindakan yang membuang data (<see cref="DialogKind.Danger"/>), tombol aktif awalnya "Tidak" supaya
/// Enter dari pemindai barcode yang tidak sengaja tidak menghapus apa pun.
/// </summary>
public static class Dialog
{
    /// <summary>Pertanyaan Ya/Tidak. True bila Ya.</summary>
    public static bool Confirm(IWin32Window? owner, string title, string message,
                               string yes = "Ya", string no = "Tidak", DialogKind kind = DialogKind.Question)
        => Show(owner, title, message, kind, yes, no) == DialogResult.Yes;

    /// <summary>Pemberitahuan dengan satu tombol OK (Enter / Esc menutup).</summary>
    public static void Info(IWin32Window? owner, string title, string message, DialogKind kind = DialogKind.Info)
        => Show(owner, title, message, kind, "OK", null);

    private static DialogResult Show(IWin32Window? owner, string title, string message, DialogKind kind, string yes, string? no)
    {
        using var f = new ThemedForm
        {
            Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = owner == null, KeyPreview = true, ClientSize = new Size(460, 200)
        };
        // Ukuran dialog ini dihitung sendiri dari skala layar (lihat S di bawah), jadi skala otomatis dimatikan.
        f.AutoScaleMode = AutoScaleMode.None;
        float S(float v) => v * f.DeviceDpi / 96f;
        int I(float v) => (int)Math.Round(S(v));

        var accent = kind switch
        {
            DialogKind.Danger or DialogKind.Error => Theme.Danger,
            DialogKind.Warning => Theme.Warn,
            DialogKind.Question => Theme.Info,
            _ => Theme.Accent
        };

        // Tinggi pesan menyesuaikan isi (maks. 360 px), lebar tetap.
        var msgFont = new Font(Theme.FontName, 11f);
        var size = TextRenderer.MeasureText(message, msgFont, new Size(I(400), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        int msgH = Math.Clamp(size.Height + I(8), I(40), I(360));
        f.ClientSize = new Size(I(460), I(24) + msgH + I(24 + 48 + 20));

        var stripe = new Panel { Dock = DockStyle.Left, Width = I(6), BackColor = accent, Tag = "ui" };
        var lbl = new Label
        {
            Text = message, Font = msgFont, ForeColor = Theme.Text, AutoSize = false, UseMnemonic = false,
            Location = new Point(I(28), I(24)), Size = new Size(I(410), msgH), Tag = "ui"
        };

        var btnYes = UiKit.MakeButton(no == null ? $"{yes}  (Enter)" : $"{yes}  (Y)", kind == DialogKind.Danger ? BtnKind.Danger : BtnKind.Primary, I(44));
        btnYes.DialogResult = no == null ? DialogResult.OK : DialogResult.Yes;
        Button? btnNo = null;
        int top = I(24) + msgH + I(24);
        if (no != null)
        {
            btnNo = UiKit.MakeButton($"{no}  (Esc)", BtnKind.Secondary, I(44));
            btnNo.DialogResult = DialogResult.No;
            btnNo.SetBounds(I(28), top, I(196), I(44));
            btnYes.SetBounds(I(242), top, I(196), I(44));
            f.Controls.Add(btnNo);
        }
        else btnYes.SetBounds(I(242), top, I(196), I(44));

        // Tombol dibuat TabStop agar bisa dipilih dengan panah/Tab; yang fokus diberi garis tebal.
        foreach (var b in new[] { btnYes, btnNo })
        {
            if (b == null) continue;
            b.TabStop = true;
            b.GotFocus += (_, _) => { b.FlatAppearance.BorderSize = 3; b.FlatAppearance.BorderColor = Theme.Text; };
            b.LostFocus += (_, _) => { b.FlatAppearance.BorderSize = b == btnYes && kind != DialogKind.Danger ? 0 : 1; b.FlatAppearance.BorderColor = b == btnYes && kind == DialogKind.Danger ? Theme.Danger : Theme.BorderStrong; };
        }

        f.Controls.Add(lbl);
        f.Controls.Add(btnYes);
        f.Controls.Add(stripe);
        f.CancelButton = btnNo ?? btnYes;

        var initial = kind == DialogKind.Danger && btnNo != null ? btnNo : btnYes;
        f.AcceptButton = null;          // Enter = tombol yang sedang fokus (perilaku bawaan tombol)
        f.KeyDown += (_, e) =>
        {
            if (btnNo != null && e.KeyCode == Keys.Y) { f.DialogResult = DialogResult.Yes; e.Handled = e.SuppressKeyPress = true; }
            else if (btnNo != null && (e.KeyCode == Keys.T || e.KeyCode == Keys.N)) { f.DialogResult = DialogResult.No; e.Handled = e.SuppressKeyPress = true; }
            else if (btnNo != null && (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right))
            {
                (btnYes.Focused ? btnNo : btnYes).Focus();
                e.Handled = e.SuppressKeyPress = true;
            }
        };
        f.Shown += (_, _) =>
        {
            initial.Focus();
            if (kind is DialogKind.Warning or DialogKind.Error or DialogKind.Danger) System.Media.SystemSounds.Exclamation.Play();
        };

        var r = owner == null ? f.ShowDialog() : f.ShowDialog(owner);
        msgFont.Dispose();
        return r;
    }
}
