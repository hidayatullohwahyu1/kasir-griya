namespace KasirATK.Forms;

/// <summary>Daftar pilihan dengan kotak filter. Enter / klik dua kali untuk memilih.</summary>
public class FrmPilihItem : ThemedForm
{
    private class Entry
    {
        public string Text { get; init; } = "";
        public object Tag { get; init; } = new();
        public override string ToString() => Text;
    }

    private readonly List<Entry> _all;
    private readonly TextBox _txt = new() { Dock = DockStyle.Top };
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11) };

    public object? SelectedTag { get; private set; }

    public FrmPilihItem(string title, IEnumerable<(string Text, object Tag)> items, string? initialFilter = null)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        ClientSize = new Size(520, 380);
        ShowInTaskbar = false;
        KeyPreview = true;

        _all = items.Select(i => new Entry { Text = i.Text, Tag = i.Tag }).ToList();
        Controls.Add(_list);
        Controls.Add(_txt);
        _list.BringToFront();

        _txt.Text = initialFilter ?? "";
        _txt.TextChanged += (_, _) => Fill();
        _txt.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down && _list.Items.Count > 0) { _list.Focus(); if (_list.SelectedIndex < 0) _list.SelectedIndex = 0; e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { Choose(); e.Handled = true; e.SuppressKeyPress = true; }
        };
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { Choose(); e.Handled = true; e.SuppressKeyPress = true; }
        };
        _list.DoubleClick += (_, _) => Choose();
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };

        Fill();
        Shown += (_, _) => { _txt.Focus(); _txt.SelectionStart = _txt.Text.Length; };
    }

    private void Fill()
    {
        var q = _txt.Text.Trim();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var e in _all)
            if (q.Length == 0 || e.Text.Contains(q, StringComparison.OrdinalIgnoreCase))
                _list.Items.Add(e);
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        _list.EndUpdate();
    }

    private void Choose()
    {
        if (_list.SelectedItem is not Entry entry) return;
        SelectedTag = entry.Tag;
        DialogResult = DialogResult.OK;
        Close();
    }
}
