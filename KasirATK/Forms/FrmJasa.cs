using System.ComponentModel;
using KasirATK.Helpers;
using KasirATK.Models;
using KasirATK.Services;
using KasirATK.UI;

namespace KasirATK.Forms;

/// <summary>
/// Daftar jasa (fotokopi, print, jilid, ...). Panel kanan berisi pilihan aturan harga bertingkat
/// dan simulator yang membandingkan hasil ALL vs MARGINAL sebelum Anda memutuskan.
/// </summary>
public class FrmJasa : ThemedForm
{
    private sealed record TierRow(string Jumlah, string Harga);
    private sealed record SimRow(string Aturan, string Total, string PerUnit);

    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false
    };
    private readonly DataGridView _gridTiers = new()
    {
        ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false, ScrollBars = ScrollBars.None,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false
    };
    private readonly DataGridView _gridSim = new()
    {
        ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false, ScrollBars = ScrollBars.None,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false
    };

    private readonly Button _btnAdd = new() { Text = "+ Tambah (F2)", Size = new Size(130, 36) };
    private readonly Button _btnEdit = new() { Text = "Ubah (Enter)", Size = new Size(120, 36) };
    private readonly Button _btnToggle = new() { Text = "Aktif / Nonaktif", Size = new Size(130, 36) };
    private readonly Button _btnSeed = new() { Text = "Pasang tarif Griya Copy", Size = new Size(190, 36) };
    private readonly CheckBox _chkAll = new() { Text = "Tampilkan nonaktif", AutoSize = true, Margin = new Padding(12, 9, 3, 3) };

    private readonly ComboBox _cmbMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 10) };
    private readonly Label _lblModeInfo = new() { AutoSize = false, ForeColor = Theme.TextMuted };
    private readonly Label _lblTierTitle = new() { AutoSize = false, Font = new Font("Segoe UI", 11, FontStyle.Bold) };
    private readonly Panel _cardTiers = MakeCard(150);
    private readonly TextBox _txtQty = new() { Text = "150", Width = 90, Font = new Font("Segoe UI", 11), TextAlign = HorizontalAlignment.Right };
    private readonly Label _lblUnit = new() { AutoSize = true, ForeColor = Theme.TextMuted };
    private readonly Label _lblBreakdown = new() { AutoSize = false };
    private readonly Label _lblDiff = new() { AutoSize = false, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
    private Panel _cardSim = null!;
    private BindingList<ServiceVariant> _items = new();
    private readonly bool _isOwner = AuthService.CurrentUser?.IsOwner == true;

    public FrmJasa()
    {
        Text = "Atur Harga (jasa & tarif)";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1220, 680);
        MinimumSize = new Size(1100, 640);
        KeyPreview = true;

        // ---------- toolbar atas
        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 58, Padding = new Padding(12, 11, 12, 0),
            WrapContents = false, BackColor = Theme.Card
        };
        UiKit.StyleButton(_btnAdd, BtnKind.Primary);
        UiKit.StyleButton(_btnEdit, BtnKind.Secondary);
        UiKit.StyleButton(_btnToggle, BtnKind.Secondary);
        UiKit.StyleButton(_btnSeed, BtnKind.Secondary);
        top.Controls.AddRange(new Control[] { _btnAdd, _btnEdit, _btnToggle, _btnSeed, _chkAll });

        // ---------- tabel jasa (kiri)
        AddCol("Jasa", "ServiceName", 130);
        AddCol("Varian", "Name", 180, fill: true);
        AddCol("Satuan", "Unit", 80);
        AddCol("Aturan", "RuleText", 220);
        AddCol("Bahan", "MaterialProductName", 160);
        AddCol("Pakai bahan", "MaterialQty", 110, "N0", true);
        AddCol("Biaya/unit", "UnitCost", 105, "N0", true);
        AddCol("Tombol cepat", "IsQuick", 120);
        AddCol("Aktif", "IsActive", 70);
        UiKit.StyleGrid(_grid, 40);

        var gridCard = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Padding = new Padding(1) };
        gridCard.Paint += (_, e) => e.Graphics.DrawRectangle(new Pen(Theme.Border), 0, 0, gridCard.Width - 1, gridCard.Height - 1);
        gridCard.Controls.Add(_grid);

        // ---------- panel kanan: 3 kartu
        var right = new Panel { Dock = DockStyle.Right, Width = 452, Padding = new Padding(14, 0, 0, 0), AutoScroll = true };
        var cardRule = BuildRuleCard();
        var cardSim = BuildSimCard();
        BuildTiersCard();
        // Dock Top: kontrol yang ditambah terakhir berada paling atas -> tambahkan dari bawah ke atas.
        right.Controls.Add(cardSim);
        right.Controls.Add(Spacer());
        right.Controls.Add(_cardTiers);
        right.Controls.Add(Spacer());
        right.Controls.Add(cardRule);

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14) };
        body.Controls.Add(gridCard);
        body.Controls.Add(right);
        gridCard.BringToFront();

        Controls.Add(body);
        Controls.Add(top);
        body.BringToFront();

        // ---------- isi & aksi
        _cmbMode.Items.Add("ALL - semua jumlah pakai harga tingkatnya");
        _cmbMode.Items.Add("MARGINAL - tiap bagian pakai tarifnya sendiri");
        _cmbMode.SelectedIndex = SettingsService.GetTierMode() == TierMode.Marginal ? 1 : 0;
        _cmbMode.Enabled = _isOwner;
        _cmbMode.SelectedIndexChanged += (_, _) =>
        {
            if (!_isOwner) { _cmbMode.SelectedIndex = SettingsService.GetTierMode() == TierMode.Marginal ? 1 : 0; return; }
            SettingsService.Set("tier_mode", PricingService.ModeToString(_cmbMode.SelectedIndex == 1 ? TierMode.Marginal : TierMode.All));
            UpdateSimulation();
        };

        _btnAdd.Click += (_, _) => AddNew();
        _btnEdit.Click += (_, _) => EditSelected();
        _btnToggle.Click += (_, _) => ToggleSelected();
        _btnSeed.Click += (_, _) => InstallGriya();
        _chkAll.CheckedChanged += (_, _) => Reload();
        _grid.SelectionChanged += (_, _) => UpdateSimulation();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditSelected(); };
        _txtQty.TextChanged += (_, _) => UpdateSimulation();

        if (!_isOwner) _btnAdd.Visible = _btnEdit.Visible = _btnToggle.Visible = _btnSeed.Visible = false;

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F2 && _isOwner) { AddNew(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter && _grid.Focused && _isOwner) { EditSelected(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) Close();
        };
        Shown += (_, _) => Reload();
    }

    // ------------------------------------------------------------------ pembuat tampilan

    private static Panel MakeCard(int height)
    {
        var p = new Panel { Dock = DockStyle.Top, Height = height, BackColor = Theme.Card, Padding = new Padding(16, 12, 16, 12) };
        p.Paint += (_, e) => e.Graphics.DrawRectangle(new Pen(Theme.Border), 0, 0, p.Width - 1, p.Height - 1);
        return p;
    }

    private static Panel Spacer() => new() { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };

    private static Label Title(string text) => new()
    {
        Text = text, AutoSize = false, Font = new Font("Segoe UI", 11, FontStyle.Bold), ForeColor = Theme.Text,
        Location = new Point(16, 12), Size = new Size(168, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
    };

    private Panel BuildRuleCard()
    {
        var card = MakeCard(168);
        _cmbMode.Location = new Point(16, 46);
        _cmbMode.Size = new Size(card.Width - 32, 30);
        _cmbMode.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _lblModeInfo.Location = new Point(16, 86);
        _lblModeInfo.Size = new Size(card.Width - 32, 70);
        _lblModeInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        card.Controls.AddRange(new Control[] { Title("Aturan harga bertingkat"), _cmbMode, _lblModeInfo });
        return card;
    }

    private void BuildTiersCard()
    {
        _lblTierTitle.Location = new Point(16, 12);
        _lblTierTitle.Size = new Size(168, 24);
        _lblTierTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        _gridTiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Jumlah", DataPropertyName = "Jumlah", Width = 150 });
        _gridTiers.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Harga per satuan", DataPropertyName = "Harga",
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        UiKit.StyleGrid(_gridTiers, 32);
        _gridTiers.Location = new Point(16, 46);
        _gridTiers.Size = new Size(_cardTiers.Width - 32, 100);
        _gridTiers.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _cardTiers.Controls.AddRange(new Control[] { _lblTierTitle, _gridTiers });
    }

    private Panel BuildSimCard()
    {
        var card = MakeCard(396);
        _cardSim = card;
        var lblQty = new Label { Text = "Jumlah yang disimulasikan", AutoSize = true, ForeColor = Theme.TextMuted, Location = new Point(16, 46) };
        _txtQty.Location = new Point(16, 68);
        _lblUnit.Location = new Point(114, 74);

        _gridSim.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Aturan", DataPropertyName = "Aturan", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 120 });
        _gridSim.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Total", DataPropertyName = "Total", Width = 110,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _gridSim.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Rata-rata/sat", DataPropertyName = "PerUnit", Width = 110,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        UiKit.StyleGrid(_gridSim, 36);
        _gridSim.Location = new Point(16, 110);
        _gridSim.Size = new Size(card.Width - 32, 42 + 36 * 2 + 2);
        _gridSim.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _gridSim.SelectionChanged += (_, _) => _gridSim.ClearSelection();

        _lblBreakdown.Location = new Point(16, 238);
        _lblBreakdown.Size = new Size(card.Width - 32, 90);
        _lblBreakdown.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _lblBreakdown.Font = new Font("Consolas", 9f);
        _lblBreakdown.ForeColor = Theme.Text;

        _lblDiff.Location = new Point(16, 334);
        _lblDiff.Size = new Size(card.Width - 32, 24);
        _lblDiff.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _lblDiff.ForeColor = Theme.AccentDark;

        card.Controls.AddRange(new Control[] { Title("Simulasi harga"), lblQty, _txtQty, _lblUnit, _gridSim, _lblBreakdown, _lblDiff });
        return card;
    }

    private void AddCol(string header, string prop, int width, string? format = null, bool right = false, bool fill = false)
    {
        DataGridViewColumn col = prop is "IsQuick" or "IsActive" ? new DataGridViewCheckBoxColumn() : new DataGridViewTextBoxColumn();
        col.HeaderText = header; col.DataPropertyName = prop; col.Width = width; col.MinimumWidth = width;
        if (fill) col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        if (format != null) col.DefaultCellStyle.Format = format;
        if (right) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        if (col is DataGridViewCheckBoxColumn) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.Columns.Add(col);
    }

    // ------------------------------------------------------------------ data

    private ServiceVariant? Selected => _grid.CurrentRow?.DataBoundItem as ServiceVariant;

    private void Reload()
    {
        var keep = Selected?.Id;
        _items = new BindingList<ServiceVariant>(ServiceCatalog.ListVariants(_chkAll.Checked));
        _grid.DataSource = _items;
        if (keep.HasValue)
            foreach (DataGridViewRow r in _grid.Rows)
                if (r.DataBoundItem is ServiceVariant v && v.Id == keep) { _grid.CurrentCell = r.Cells[0]; break; }
        UpdateSimulation();
    }

    private void UpdateSimulation()
    {
        bool marginal = _cmbMode.SelectedIndex == 1;
        _lblModeInfo.Text = marginal
            ? "MARGINAL: jumlah dipecah per tingkat. Tiap bagian memakai tarifnya sendiri, lalu dijumlahkan. Harga selalu naik mulus mengikuti jumlah."
            : "ALL: seluruh jumlah memakai harga tingkat yang dicapai. Contoh: 150 lembar semuanya dihitung tarif 101+. Seperti diskon grosir.";

        var v = Selected;
        if (v == null)
        {
            _lblTierTitle.Text = "Tarif (pilih satu varian)";
            _gridTiers.DataSource = new List<TierRow>();
            _gridSim.DataSource = new List<SimRow>();
            _lblBreakdown.Text = ""; _lblDiff.Text = ""; _lblUnit.Text = "";
            return;
        }

        var tiers = ServiceCatalog.GetTiers(v.Id).OrderBy(t => t.MinQty).ToList();
        _lblTierTitle.Text = $"Tarif: {v.ServiceName} {v.Name}".Trim();
        _lblUnit.Text = v.Unit;

        var rows = tiers.Select((t, i) => new TierRow(
            i + 1 < tiers.Count
                ? (t.MinQty == tiers[i + 1].MinQty - 1 ? $"{t.MinQty:N0}" : $"{t.MinQty:N0} - {tiers[i + 1].MinQty - 1:N0}")
                : $"{t.MinQty:N0} +",
            CurrencyHelper.Format(t.Price))).ToList();
        _gridTiers.DataSource = rows;
        int th = 38 + 32 * Math.Max(1, rows.Count) + 2;
        _gridTiers.Height = th;
        _cardTiers.Height = 46 + th + 14;

        if (!CurrencyHelper.TryParse(_txtQty.Text, out var qty) || qty <= 0 || tiers.Count == 0)
        {
            _gridSim.DataSource = new List<SimRow>();
            _lblBreakdown.Text = "Isi jumlah lebih dari 0.";
            _lblDiff.Text = "";
            return;
        }

        var all = PricingService.Calculate(tiers, qty, TierMode.All);
        var mar = PricingService.Calculate(tiers, qty, TierMode.Marginal);
        _gridSim.DataSource = new List<SimRow>
        {
            new(marginal ? "ALL" : "ALL  (dipakai)", CurrencyHelper.Format(all.Total), CurrencyHelper.Format(all.UnitPrice)),
            new(marginal ? "MARGINAL  (dipakai)" : "MARGINAL", CurrencyHelper.Format(mar.Total), CurrencyHelper.Format(mar.UnitPrice))
        };
        HighlightActive(marginal ? 1 : 0);

        // Rincian langkah hitung
        var tierAll = tiers.LastOrDefault(t => t.MinQty <= qty) ?? tiers[0];
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("ALL:");
        sb.AppendLine($"  {qty:N0} x {CurrencyHelper.Number(tierAll.Price)} = {CurrencyHelper.Number(all.Total)}");
        sb.AppendLine("MARGINAL:");
        for (int i = 0; i < tiers.Count; i++)
        {
            long from = i == 0 ? 1 : tiers[i].MinQty;
            if (from > qty) break;
            long to = i == tiers.Count - 1 ? qty : Math.Min(qty, tiers[i + 1].MinQty - 1);
            sb.AppendLine($"  {to - from + 1:N0} x {CurrencyHelper.Number(tiers[i].Price)} = {CurrencyHelper.Number((to - from + 1) * tiers[i].Price)}");
        }
        sb.Append($"  Total = {CurrencyHelper.Number(mar.Total)}");
        if (v.InputMode == InputModes.Thickness)
        {
            sb.Append($"\nDI KASIR: tebal {qty:N0} lembar = {CurrencyHelper.Number(PricingService.PriceBySize(tiers, qty))} per buku");
            if (v.MaxSize > 0 && qty > v.MaxSize) sb.Append($"\n  (lebih dari {v.MaxSize} lembar: pakai Lainnya)");
        }
        else if (v.PackQty > 1 || !string.IsNullOrWhiteSpace(v.PriceGroup))
        {
            var k = PricingService.PriceLine(tiers, qty, string.IsNullOrWhiteSpace(v.PriceGroup) ? null : qty,
                v.PackQty, v.PackPrice, marginal ? TierMode.Marginal : TierMode.All);
            sb.Append($"\nDI KASIR (paket/partai): {CurrencyHelper.Number(k.Total)}" + (k.Detail.Length > 0 ? $"  ({k.Detail})" : ""));
        }
        _lblBreakdown.Text = sb.ToString();
        int lines = _lblBreakdown.Text.Split('\n').Length;
        _lblBreakdown.Height = lines * 17 + 4;
        _lblDiff.Top = _lblBreakdown.Bottom + 6;
        _cardSim.Height = _lblDiff.Bottom + 16;

        var diff = mar.Total - all.Total;
        _lblDiff.Text = diff == 0 ? "Hasil ALL dan MARGINAL sama untuk jumlah ini."
            : diff > 0 ? $"MARGINAL lebih mahal {CurrencyHelper.Format(diff)} dari ALL."
            : $"ALL lebih mahal {CurrencyHelper.Format(-diff)} dari MARGINAL.";
    }

    private void HighlightActive(int index)
    {
        for (int i = 0; i < _gridSim.Rows.Count; i++)
        {
            var st = _gridSim.Rows[i].DefaultCellStyle;
            bool on = i == index;
            st.BackColor = on ? Theme.AccentSoft : Theme.Card;
            st.SelectionBackColor = st.BackColor;
            st.Font = new Font("Segoe UI", 9.5f, on ? FontStyle.Bold : FontStyle.Regular);
        }
        _gridSim.ClearSelection();
    }

    /// <summary>Pasang daftar harga "Aturan Harga Griya Copy". Varian lain dinonaktifkan (tidak dihapus) setelah konfirmasi.</summary>
    private void InstallGriya()
    {
        var others = ServiceCatalog.ListNonGriyaActive();
        var msg = "Pasang tarif sesuai \"Aturan Harga Griya Copy\" (berlaku 2 Desember 2026):\n" +
                  "fotokopi 1 & 2 sisi, print hitam putih & warna, jilid lakban & spiral, laminating.\n\n" +
                  "Varian dengan nama yang sama diperbarui; bahan yang sudah ditautkan tetap. Aturan tarif diset ALL.";
        if (others.Count > 0)
            msg += $"\n\n{others.Count} varian lain akan DINONAKTIFKAN (tidak dihapus, nota lama tetap aman):\n" +
                   string.Join("\n", others.Take(8).Select(v => "  • " + v.FullName)) + (others.Count > 8 ? "\n  • ..." : "");
        if (!Dialog.Confirm(this, "Pasang tarif Griya Copy", msg, "Pasang", "Batal", DialogKind.Question)) return;

        try
        {
            var (installed, off) = ServiceCatalog.InstallGriyaTariff();
            _cmbMode.SelectedIndex = 0;
            Dialog.Info(this, "Tarif Griya Copy",
                $"{installed} varian terpasang" + (off > 0 ? $", {off} varian lain dinonaktifkan." : ".") +
                "\n\nBuka ulang layar Kasir agar tombol baru tampil.", DialogKind.Info);
        }
        catch (Exception ex)
        {
            Dialog.Info(this, "Tarif Griya Copy", "Gagal memasang tarif. Tidak ada data yang berubah.\n\n" + ex.Message, DialogKind.Error);
        }
        Reload();
    }

    private void AddNew()
    {
        using var dlg = new FrmJasaEdit(null);
        if (dlg.ShowDialog(this) == DialogResult.OK) Reload();
    }

    private void EditSelected()
    {
        if (Selected == null) return;
        using var dlg = new FrmJasaEdit(Selected);
        if (dlg.ShowDialog(this) == DialogResult.OK) Reload();
    }

    private void ToggleSelected()
    {
        var v = Selected;
        if (v == null) return;
        var action = v.IsActive ? "menonaktifkan" : "mengaktifkan";
        if (!Dialog.Confirm(this, "Konfirmasi", $"Yakin {action} \"{v.ServiceName} {v.Name}\"?", "Ya", "Tidak", DialogKind.Question)) return;
        ServiceCatalog.SetVariantActive(v.Id, !v.IsActive);
        Reload();
    }
}
