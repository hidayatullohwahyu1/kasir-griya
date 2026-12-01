using KasirATK.UI;
using KasirATK.Helpers;

namespace KasirATK.Forms;

/// <summary>Dialog menerima cicilan / pelunasan piutang.</summary>
public class FrmTerimaBayar : ThemedForm
{
    private readonly long _remaining;
    private readonly ComboBox _cmbMethod = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
    private readonly TextBox _txtAmount = new() { Width = 320, Font = new Font("Segoe UI", 14), TextAlign = HorizontalAlignment.Right };
    private readonly Label _lblError = new() { ForeColor = Theme.Error, AutoSize = true, MaximumSize = new Size(320, 0) };

    public string Method => _cmbMethod.SelectedIndex switch { 1 => "TRANSFER", 2 => "QRIS", _ => "TUNAI" };
    public long Amount { get; private set; }

    public FrmTerimaBayar(string invoiceNo, string customer, long remaining)
    {
        _remaining = remaining;
        Text = "Terima pembayaran";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(370, 320);

        _cmbMethod.Items.AddRange(new object[] { "Tunai", "Transfer", "QRIS" });
        _cmbMethod.SelectedIndex = 0;
        _txtAmount.Text = remaining.ToString();

        var ok = new Button { Text = "SIMPAN (Enter)", Height = 42, Dock = DockStyle.Bottom };
        var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(16) };
        p.Controls.Add(new Label { Text = $"Nota {invoiceNo}\nPelanggan: {customer}\nSisa piutang: {CurrencyHelper.Format(remaining)}", AutoSize = true, Font = new Font("Segoe UI", 11, FontStyle.Bold) });
        p.Controls.Add(new Label { Text = "Metode bayar", AutoSize = true, Margin = new Padding(3, 12, 3, 0) });
        p.Controls.Add(_cmbMethod);
        p.Controls.Add(new Label { Text = "Jumlah dibayar (boleh dicicil)", AutoSize = true, Margin = new Padding(3, 12, 3, 0) });
        p.Controls.Add(_txtAmount);
        p.Controls.Add(_lblError);
        Controls.Add(p);
        Controls.Add(ok);
        p.BringToFront();
        AcceptButton = ok;

        ok.Click += (_, _) =>
        {
            if (!CurrencyHelper.TryParse(_txtAmount.Text, out var a) || a <= 0) { _lblError.Text = "Jumlah harus angka lebih dari 0."; return; }
            if (a > _remaining) { _lblError.Text = $"Melebihi sisa piutang ({CurrencyHelper.Format(_remaining)})."; return; }
            Amount = a;
            DialogResult = DialogResult.OK;
            Close();
        };
        Shown += (_, _) => { _txtAmount.Focus(); _txtAmount.SelectAll(); };
    }
}
