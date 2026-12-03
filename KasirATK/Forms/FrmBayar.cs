using KasirATK.UI;
using KasirATK.Helpers;

namespace KasirATK.Forms;

/// <summary>
/// Dialog pembayaran: tunai / transfer / QRIS, uang diterima, kembalian.
/// Jika allowPartial = true (pelanggan sudah dipilih), kasir boleh membayar sebagian; sisanya jadi piutang.
/// </summary>
public class FrmBayar : ThemedForm
{
    private readonly long _dueNormal;
    private readonly long? _dueBon;
    /// <summary>Tagihan: bila bayar sebagian (bon) dan ada harga bon, pakai total harga bon.</summary>
    private long _due => Partial && _dueBon is long b ? b : _dueNormal;
    private readonly Label _lblTotal = new()
    {
        Font = new Font("Segoe UI", 20, FontStyle.Bold), AutoSize = false, Height = 56, Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleCenter
    };
    private readonly Label _lblBon = new() { AutoSize = true, MaximumSize = new Size(400, 0), ForeColor = Theme.WarnText, Margin = new Padding(3, 2, 3, 3) };

    /// <summary>Nota bon: dibayar sebagian / belum dibayar, sisa jadi piutang (harga bon berlaku).</summary>
    public bool IsBon { get; private set; }
    private readonly ComboBox _cmbMethod = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 12) };
    private readonly CheckBox _chkPartial = new() { Text = "Bayar sebagian (sisa jadi piutang)", AutoSize = true, Margin = new Padding(3, 10, 3, 3) };
    private readonly Label _lblReceived = new() { Text = "Uang diterima", AutoSize = true, Margin = new Padding(3, 12, 3, 3) };
    private readonly TextBox _txtReceived = new() { Font = new Font("Segoe UI", 16), TextAlign = HorizontalAlignment.Right };
    private readonly Label _lblChange = new() { Font = new Font("Segoe UI", 14, FontStyle.Bold), AutoSize = true };
    private readonly Label _lblError = new() { ForeColor = Theme.Error, AutoSize = true };
    private readonly Button _btnOk = new() { Text = "SIMPAN (Enter)", Height = 44, Dock = DockStyle.Bottom };

    public string Method => _cmbMethod.SelectedIndex switch { 1 => "TRANSFER", 2 => "QRIS", _ => "TUNAI" };

    /// <summary>Uang yang diserahkan pelanggan (untuk kembalian tunai).</summary>
    public long Received { get; private set; }

    /// <summary>Jumlah yang diakui sebagai pembayaran sekarang (0 .. dueNow).</summary>
    public long PaidNow { get; private set; }

    private bool Partial => _chkPartial.Visible && _chkPartial.Checked;

    /// <param name="dueBon">Tagihan bila nota jadi bon (harga bon), atau null bila sama dengan dueNow.</param>
    public FrmBayar(long dueNow, bool allowPartial, long? dueBon = null)
    {
        _dueNormal = dueNow;
        _dueBon = dueBon is long db && db != dueNow ? db : null;
        Text = "Pembayaran";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(440, 510);
        AcceptButton = _btnOk;
        KeyPreview = true;


        _cmbMethod.Items.AddRange(new object[] { "Tunai", "Transfer", "QRIS" });
        _cmbMethod.SelectedIndex = 0;
        _chkPartial.Visible = allowPartial && dueNow > 0;

        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), FlowDirection = FlowDirection.TopDown, WrapContents = false };
        panel.Controls.Add(new Label { Text = "Metode bayar   (F1 Tunai  •  F2 Transfer  •  F3 QRIS)", AutoSize = true });
        _cmbMethod.Width = 400;
        panel.Controls.Add(_cmbMethod);
        panel.Controls.Add(_chkPartial);
        panel.Controls.Add(_lblBon);
        panel.Controls.Add(_lblReceived);
        _txtReceived.Width = 400;
        panel.Controls.Add(_txtReceived);

        var quick = new FlowLayoutPanel { Width = 400, AutoSize = true };
        AddQuick(quick, "Uang pas  F5", () => _due);
        foreach (var v in new long[] { 5000, 10000, 20000, 50000, 100000 }) AddQuick(quick, CurrencyHelper.Number(v), () => v);
        panel.Controls.Add(quick);

        panel.Controls.Add(_lblChange);
        panel.Controls.Add(_lblError);

        Controls.Add(panel);
        Controls.Add(_lblTotal);
        Controls.Add(_btnOk);
        panel.BringToFront();

        _cmbMethod.SelectedIndexChanged += (_, _) => Refresh_();
        _chkPartial.CheckedChanged += (_, _) => Refresh_();
        _txtReceived.TextChanged += (_, _) => UpdateInfo();
        _btnOk.Click += (_, _) => Confirm();
        Refresh_();
        Shown += (_, _) => _txtReceived.Focus();

        // Keyboard-first: semua bisa tanpa mouse. Esc = batal, Enter = simpan.
        if (_chkPartial.Visible) _chkPartial.Text += "   (F4)";
        KeyDown += (_, e) =>
        {
            switch (e.KeyCode)
            {
                case Keys.F1: _cmbMethod.SelectedIndex = 0; break;
                case Keys.F2: _cmbMethod.SelectedIndex = 1; break;
                case Keys.F3: _cmbMethod.SelectedIndex = 2; break;
                case Keys.F4: if (_chkPartial.Visible) _chkPartial.Checked = !_chkPartial.Checked; break;
                case Keys.F5:
                    if (Method == "TUNAI" || Partial) _txtReceived.Text = _due.ToString();
                    break;
                case Keys.Escape: DialogResult = DialogResult.Cancel; Close(); break;
                default: return;
            }
            if (_txtReceived.Enabled) { _txtReceived.Focus(); _txtReceived.SelectionStart = _txtReceived.Text.Length; }
            else _btnOk.Focus();
            e.Handled = e.SuppressKeyPress = true;
        };
    }

    private void AddQuick(FlowLayoutPanel host, string text, Func<long> amount)
    {
        var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(60, 34), TabStop = false };
        b.Click += (_, _) =>
        {
            if (Method != "TUNAI" && !Partial) return;
            _txtReceived.Text = amount().ToString();
            _txtReceived.Focus();
            _txtReceived.SelectionStart = _txtReceived.Text.Length;
        };
        host.Controls.Add(b);
    }

    private void Refresh_()
    {
        bool cash = Method == "TUNAI";
        _lblTotal.Text = "BAYAR  " + CurrencyHelper.Format(_due);
        _lblBon.Visible = Partial && _dueBon != null;
        _lblBon.Text = _dueBon == null ? "" :
            "Harga bon berlaku untuk jasa yang punya harga bon (mis. fotokopi), tanpa paket dan harga partai. " +
            $"Tagihan lunas: {CurrencyHelper.Format(_dueNormal)}.";
        _lblReceived.Text = Partial ? (cash ? "Uang diterima (boleh kurang dari tagihan)" : "Jumlah dibayar sekarang") : "Uang diterima";
        // Tunai: selalu bisa diketik. Non-tunai: hanya bisa diketik bila bayar sebagian.
        _txtReceived.Enabled = cash || Partial;
        if (!cash && !Partial) _txtReceived.Text = _due.ToString();
        else _txtReceived.Clear();
        UpdateInfo();
    }

    private void UpdateInfo()
    {
        _lblError.Text = "";
        bool cash = Method == "TUNAI";
        CurrencyHelper.TryParse(_txtReceived.Text, out var entered);

        if (Partial)
        {
            var rest = _due - Math.Min(Math.Max(entered, 0), _due);
            _lblChange.Text = _txtReceived.Text.Length == 0 ? "" : "Sisa piutang: " + CurrencyHelper.Format(rest);
            _lblChange.ForeColor = Theme.WarnText;
            return;
        }
        if (!cash) { _lblChange.Text = "Pastikan uang sudah masuk."; _lblChange.ForeColor = Theme.TextMuted; return; }

        var diff = entered - _due;
        _lblChange.Text = entered == 0 ? "" : diff >= 0 ? "Kembalian: " + CurrencyHelper.Format(diff) : "Kurang: " + CurrencyHelper.Format(-diff);
        _lblChange.ForeColor = diff >= 0 ? Theme.Ok : Theme.Error;
    }

    private void Confirm()
    {
        if (Partial)
        {
            if (!CurrencyHelper.TryParse(_txtReceived.Text, out var paid)) paid = 0;   // kosong = 0 (belum bayar sama sekali)
            if (paid < 0 || paid >= _due)
            {
                _lblError.Text = "Untuk bayar sebagian, isi jumlah kurang dari tagihan (boleh 0). Jika lunas, hilangkan centang.";
                return;
            }
            PaidNow = paid;
            Received = paid;
            IsBon = true;     // dicatat sekarang: setelah dialog tertutup, centang tidak lagi terbaca "terlihat"
        }
        else if (Method == "TUNAI")
        {
            if (!CurrencyHelper.TryParse(_txtReceived.Text, out var recv) || recv < _due)
            {
                _lblError.Text = "Uang diterima kurang dari total.";
                return;
            }
            Received = recv;
            PaidNow = _due;
        }
        else
        {
            Received = _due;
            PaidNow = _due;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
