using KasirATK.UI;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;

namespace KasirATK.Forms;

/// <summary>Dialog tutup kas: tampilkan kas seharusnya, kasir mengetik uang hasil hitung, selisih langsung terlihat.</summary>
public class FrmTutupKas : ThemedForm
{
    private readonly ShiftRow _shift;
    private readonly long _expected;
    private readonly TextBox _txtCounted = new() { Font = new Font("Segoe UI", 16), TextAlign = HorizontalAlignment.Right, Width = 340 };
    private readonly TextBox _txtNote = new() { Width = 340 };
    private readonly Label _lblDiff = new() { AutoSize = true, Font = new Font("Segoe UI", 14, FontStyle.Bold) };
    private readonly Label _lblError = new() { AutoSize = true, ForeColor = Theme.Error, MaximumSize = new Size(340, 0) };

    public long Difference { get; private set; }

    public FrmTutupKas(ShiftRow shift)
    {
        _shift = shift;
        var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var b = CashService.Compute(shift.OpeningCash, shift.OpenedAt, now);
        _expected = b.Expected;

        Text = "Tutup kas";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(390, 470);

        var ok = new Button { Text = "TUTUP KAS (Enter)", Height = 44, Dock = DockStyle.Bottom };
        var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(16) };
        p.Controls.Add(new Label
        {
            AutoSize = true, Font = new Font("Segoe UI", 11),
            Text = $"Dibuka   : {shift.OpenedAt}\n" +
                   $"Kas awal : {CurrencyHelper.Format(b.Opening)}\n" +
                   $"+ Tunai masuk (jual, DP, cicilan) : {CurrencyHelper.Format(b.CashPayments)}\n" +
                   $"- Pengeluaran dari laci : {CurrencyHelper.Format(b.CashExpenses)}\n"
        });
        p.Controls.Add(new Label { AutoSize = true, Font = new Font("Segoe UI", 13, FontStyle.Bold), Text = "KAS SEHARUSNYA  " + CurrencyHelper.Format(_expected) });
        p.Controls.Add(new Label { AutoSize = true, Text = "Hitung uang tunai di laci, ketik jumlahnya:", Margin = new Padding(3, 14, 3, 0) });
        p.Controls.Add(_txtCounted);
        p.Controls.Add(_lblDiff);
        p.Controls.Add(new Label { AutoSize = true, Text = "Catatan (mis. alasan selisih):", Margin = new Padding(3, 8, 3, 0) });
        p.Controls.Add(_txtNote);
        p.Controls.Add(_lblError);
        Controls.Add(p);
        Controls.Add(ok);
        p.BringToFront();
        AcceptButton = ok;

        _txtCounted.TextChanged += (_, _) => UpdateDiff();
        ok.Click += (_, _) => Confirm();
        Shown += (_, _) => _txtCounted.Focus();
    }

    private void UpdateDiff()
    {
        _lblError.Text = "";
        if (!CurrencyHelper.TryParse(_txtCounted.Text, out var counted)) { _lblDiff.Text = ""; return; }
        var d = counted - _expected;
        _lblDiff.Text = d == 0 ? "PAS" : d > 0 ? "Lebih " + CurrencyHelper.Format(d) : "Kurang " + CurrencyHelper.Format(-d);
        _lblDiff.ForeColor = d == 0 ? Theme.Ok : d > 0 ? Theme.WarnText : Theme.Error;
    }

    private void Confirm()
    {
        if (!CurrencyHelper.TryParse(_txtCounted.Text, out var counted)) { _lblError.Text = "Ketik jumlah uang hasil hitung (angka)."; return; }
        try
        {
            var (_, diff) = CashService.Close(_shift.Id, counted, _txtNote.Text);
            Difference = diff;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { _lblError.Text = ex.Message; }
    }
}
