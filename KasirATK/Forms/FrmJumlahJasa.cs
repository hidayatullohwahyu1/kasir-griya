using KasirATK.Helpers;
using KasirATK.UI;

namespace KasirATK.Forms;

/// <summary>
/// Kotak isian dua angka untuk jasa: "Halaman" + "Rangkap" (fotokopi/print) atau "Tebal" + "Jumlah buku" (jilid).
/// Keyboard: ketik angka pertama, Enter -> kotak kedua, Enter -> OK. Esc = batal.
/// Rincian (lembar dan harga) diperbarui saat mengetik lewat fungsi preview.
/// </summary>
public class FrmJumlahJasa : ThemedForm
{
    private readonly TextBox _txt1 = new() { Font = new Font(Theme.FontName, 16), TextAlign = HorizontalAlignment.Right, Width = 150 };
    private readonly TextBox _txt2 = new() { Font = new Font(Theme.FontName, 16), TextAlign = HorizontalAlignment.Right, Width = 150 };
    private readonly Label _lblPreview = new() { AutoSize = false, Font = Theme.Body, UseMnemonic = false };
    private readonly Func<long, long, (bool Ok, string Text)> _preview;

    public long Value1 { get; private set; }
    public long Value2 { get; private set; }

    public FrmJumlahJasa(string title, string label1, string label2, long default2, Func<long, long, (bool Ok, string Text)> preview)
    {
        _preview = preview;
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        ClientSize = new Size(440, 270);

        var lbl1 = new Label { Text = label1, AutoSize = false, Location = new Point(20, 24), Size = new Size(230, 34), Font = Theme.BodyBold, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        var lbl2 = new Label { Text = label2, AutoSize = false, Location = new Point(20, 72), Size = new Size(230, 34), Font = Theme.BodyBold, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        _txt1.Location = new Point(270, 22);
        _txt2.Location = new Point(270, 70);
        _txt2.Text = default2.ToString();
        _lblPreview.Location = new Point(20, 120);
        _lblPreview.Size = new Size(400, 84);

        var ok = UiKit.MakeButton("OK  (Enter)", BtnKind.Primary, 40);
        var cancel = UiKit.MakeButton("Batal  (Esc)", BtnKind.Secondary, 40);
        ok.Width = 150; cancel.Width = 120;
        ok.Location = new Point(140, 214);
        cancel.Location = new Point(300, 214);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;

        Controls.AddRange(new Control[] { lbl1, _txt1, lbl2, _txt2, _lblPreview, ok, cancel });

        _txt1.TextChanged += (_, _) => UpdatePreview();
        _txt2.TextChanged += (_, _) => UpdatePreview();
        _txt1.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            if (Read1(out long _)) { _txt2.Focus(); _txt2.SelectAll(); }
        };
        _txt2.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            Accept();
        };
        ok.Click += (_, _) => Accept();
        Shown += (_, _) => { _txt1.Focus(); UpdatePreview(); };
    }

    private bool Read1(out long v) => CurrencyHelper.TryParse(_txt1.Text, out v) && v > 0;
    private bool Read2(out long v) => CurrencyHelper.TryParse(_txt2.Text, out v) && v > 0;

    private void UpdatePreview()
    {
        if (!Read1(out var a) || !Read2(out var b))
        {
            _lblPreview.ForeColor = Theme.TextMuted;
            _lblPreview.Text = "Isi kedua angka (lebih dari 0).";
            return;
        }
        var (ok, text) = _preview(a, b);
        _lblPreview.ForeColor = ok ? Theme.Text : Theme.Danger;
        _lblPreview.Text = text;
    }

    private void Accept()
    {
        if (!Read1(out var a)) { _txt1.Focus(); _txt1.SelectAll(); UpdatePreview(); return; }
        if (!Read2(out var b)) { _txt2.Focus(); _txt2.SelectAll(); UpdatePreview(); return; }
        if (!_preview(a, b).Ok) { System.Media.SystemSounds.Exclamation.Play(); _txt1.Focus(); _txt1.SelectAll(); return; }
        Value1 = a;
        Value2 = b;
        DialogResult = DialogResult.OK;
        Close();
    }
}
