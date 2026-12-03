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
    private readonly Label _lblMoney = new() { AutoSize = false, Font = Theme.BodyBold, UseMnemonic = false, ForeColor = Theme.AccentDark };
    private readonly Func<long, long, (bool Ok, string Text)> _preview;
    private readonly Func<long, (long Value1, string Note)>? _fromMoney;
    private bool _settingFromMoney;

    private readonly TextBox _txtNote = new() { Font = new Font(Theme.FontName, 12), Width = 290, MaxLength = 40 };

    public long Value1 { get; private set; }
    public long Value2 { get; private set; }
    /// <summary>Keterangan / nama dokumen (boleh kosong), mis. "Perbup 38".</summary>
    public string Note { get; private set; } = "";
    /// <summary>Keterangan yang sedang diketik (untuk perkiraan harga sebelum OK).</summary>
    public string CurrentNote => _txtNote.Text.Trim();

    /// <param name="fromMoney">
    /// Bila diisi, tampil tombol "Hitung dari uang (F5)": kasir mengetik uang pembeli, fungsi ini mengembalikan
    /// angka pertama terbanyak yang cukup (Value1 = 0 bila tidak cukup) dan catatan untuk ditampilkan; angka kedua menjadi 1.
    /// </param>
    public FrmJumlahJasa(string title, string label1, string label2, long default2, Func<long, long, (bool Ok, string Text)> preview,
        Func<long, (long Value1, string Note)>? fromMoney = null, string note = "")
    {
        _preview = preview;
        _fromMoney = fromMoney;
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        ClientSize = new Size(480, 330);

        var lbl1 = new Label { Text = label1, AutoSize = false, Location = new Point(20, 24), Size = new Size(230, 34), Font = Theme.BodyBold, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        var lbl2 = new Label { Text = label2, AutoSize = false, Location = new Point(20, 72), Size = new Size(230, 34), Font = Theme.BodyBold, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        var lbl3 = new Label { Text = "Keterangan\n(opsional)", AutoSize = false, Location = new Point(20, 116), Size = new Size(140, 40), Font = Theme.Body, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        _txt1.Location = new Point(310, 22);
        _txt2.Location = new Point(310, 70);
        _txt2.Text = default2.ToString();
        // Keterangan, mis. "Perbup 38": baris tidak digabung dengan dokumen lain dan nama dokumen tercetak di nota.
        _txtNote.Location = new Point(170, 122);
        _txtNote.Text = note;
        _txtNote.PlaceholderText = "mis. Perbup 38";
        _lblPreview.Location = new Point(20, 166);
        _lblPreview.Size = new Size(440, 64);
        _lblMoney.Location = new Point(20, 232);
        _lblMoney.Size = new Size(440, 26);

        var ok = UiKit.MakeButton("OK  (Enter)", BtnKind.Primary, 40);
        var cancel = UiKit.MakeButton("Batal  (Esc)", BtnKind.Secondary, 40);
        ok.Width = 130; cancel.Width = 110;
        ok.Location = new Point(220, 272);
        cancel.Location = new Point(360, 272);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;

        Controls.AddRange(new Control[] { lbl1, _txt1, lbl2, _txt2, lbl3, _txtNote, _lblPreview, _lblMoney, ok, cancel });

        if (fromMoney != null)
        {
            var money = UiKit.MakeButton("Hitung dari uang  (F5)", BtnKind.Secondary, 40);
            money.Width = 190;
            money.Location = new Point(20, 272);
            money.Click += (_, _) => FromMoney();
            Controls.Add(money);
            KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.F5) return;
                e.Handled = e.SuppressKeyPress = true;
                FromMoney();
            };
        }

        _txt1.TextChanged += (_, _) => { if (!_settingFromMoney) _lblMoney.Text = ""; UpdatePreview(); };
        _txt2.TextChanged += (_, _) => { if (!_settingFromMoney) _lblMoney.Text = ""; UpdatePreview(); };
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
        _txtNote.TextChanged += (_, _) => UpdatePreview();
        _txtNote.KeyDown += (_, e) =>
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

    /// <summary>Kasir mengetik uang pembeli; angka pertama diisi jumlah terbanyak yang cukup, rangkap = 1.</summary>
    private void FromMoney()
    {
        if (_fromMoney == null) return;
        var text = InputBox.Show(this, "Hitung dari uang", "Uang pembeli (Rp), mis. 3000:");
        if (text == null) { _txt1.Focus(); return; }
        if (!CurrencyHelper.TryParse(text, out var amount) || amount <= 0)
        {
            _lblMoney.ForeColor = Theme.Danger;
            _lblMoney.Text = "Uang harus angka lebih dari 0.";
            return;
        }

        var (value, note) = _fromMoney(amount);
        _settingFromMoney = true;
        try
        {
            if (value > 0)
            {
                _txt1.Text = value.ToString();
                _txt2.Text = "1";
            }
            _lblMoney.ForeColor = value > 0 ? Theme.AccentDark : Theme.Danger;
            _lblMoney.Text = note;
        }
        finally { _settingFromMoney = false; }
        _txt1.Focus();
        _txt1.SelectAll();
    }

    private void Accept()
    {
        if (!Read1(out var a)) { _txt1.Focus(); _txt1.SelectAll(); UpdatePreview(); return; }
        if (!Read2(out var b)) { _txt2.Focus(); _txt2.SelectAll(); UpdatePreview(); return; }
        if (!_preview(a, b).Ok) { System.Media.SystemSounds.Exclamation.Play(); _txt1.Focus(); _txt1.SelectAll(); return; }
        Value1 = a;
        Value2 = b;
        Note = _txtNote.Text.Trim();
        DialogResult = DialogResult.OK;
        Close();
    }
}
