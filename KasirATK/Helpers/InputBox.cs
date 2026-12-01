namespace KasirATK.Helpers;

/// <summary>Kotak input teks sederhana. Mengembalikan null jika dibatalkan.</summary>
public static class InputBox
{
    public static string? Show(IWin32Window owner, string title, string prompt, string defaultValue = "")
    {
        using var f = new KasirATK.Forms.ThemedForm
        {
            Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(380, 140), MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
        };
        var lbl = new Label { Text = prompt, Left = 12, Top = 12, Width = 356, Height = 40, AutoSize = false };
        var txt = new TextBox { Left = 12, Top = 56, Width = 356, Text = defaultValue };
        var ok = new Button { Text = "OK", Left = 200, Top = 96, Width = 80, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Batal", Left = 288, Top = 96, Width = 80, DialogResult = DialogResult.Cancel };
        f.Controls.AddRange(new Control[] { lbl, txt, ok, cancel });
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        f.Shown += (_, _) => { txt.SelectAll(); txt.Focus(); };
        return f.ShowDialog(owner) == DialogResult.OK ? txt.Text : null;
    }
}
