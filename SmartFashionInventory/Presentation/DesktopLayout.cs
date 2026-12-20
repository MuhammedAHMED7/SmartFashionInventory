using DevExpress.XtraEditors;
using SmartFashionInventory.IdentityUi;

namespace SmartFashionInventory.Presentation;

internal static class DesktopLayout
{
    internal static TableLayoutPanel Entry(CrimsonForm form, string title, string detail, Size normal, Size minimum)
    {
        form.Text = title;
        form.ClientSize = normal;
        form.MinimumSize = minimum;
        form.StartPosition = FormStartPosition.CenterParent;
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        form.Controls.Add(split);

        var identity = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        CrimsonTheme.WithSurface(identity, Surface.Sidebar);
        var brand = StaffUi.Layout(identity);
        var signature = new PictureBox { Image = CrimsonForm.Mark.ToBitmap(), Size = new Size(54, 54),
            SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "SmartFashionInventory Pro" };
        signature.Disposed += (_, _) => signature.Image?.Dispose();
        brand.Add(signature);
        signature.Dock = DockStyle.None;
        signature.Anchor = AnchorStyles.Left;
        brand.Add(CrimsonTheme.Label("SmartFashionInventory Pro", CrimsonTheme.Strong));
        brand.Add(Rule(Surface.Sidebar, 20));
        var mark = new BrandMark(60, CrimsonTheme.Champagne) { Anchor = AnchorStyles.Left };
        brand.Add(mark);
        mark.Dock = DockStyle.None;
        mark.Visible = DesktopAppearance.Current.HasLogo;
        static string EntryName(string name) => name == DesktopPreferences.ApplicationName ? "SmartFashion\nInventory" : name;
        var name = CrimsonTheme.Label(EntryName(DesktopAppearance.Current.StoreName), CrimsonTheme.Brand);
        brand.Add(name);
        brand.Add(CrimsonTheme.Label("Mağaza ve stok yönetimi", CrimsonTheme.Body, muted: true));
        void UpdateBrand()
        {
            name.Text = EntryName(DesktopAppearance.Current.StoreName);
            name.AccessibleName = DesktopAppearance.Current.StoreName;
            mark.Reload();
            mark.Visible = DesktopAppearance.Current.HasLogo;
        }
        var settings = DesktopAppearance.Current;
        settings.BrandingChanged += UpdateBrand;
        form.Disposed += (_, _) => settings.BrandingChanged -= UpdateBrand;
        split.Controls.Add(identity, 0, 0);

        var content = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        CrimsonTheme.WithSurface(content, Surface.Card);
        var fields = StaffUi.Layout(content);
        void PositionContent()
        {
            var dpi = form.DeviceDpi / 96d;
            var margin = (int)(24 * dpi);
            var inset = Math.Max(margin, (content.Width - (int)(520 * dpi)) / 2);
            var top = Math.Max(margin, (content.Height - (int)((form is ServerConnectionForm ? 350 : normal.Height - 40) * dpi)) / 2);
            fields.Padding = new Padding(inset, top, inset, margin);
            var left = Math.Max(margin, (identity.Width - (int)(350 * dpi)) / 2);
            brand.Padding = new Padding(left, Math.Max(margin, (identity.Height - (int)(300 * dpi)) / 2), left, margin);
        }
        content.SizeChanged += (_, _) => PositionContent();
        identity.SizeChanged += (_, _) => PositionContent();
        PositionContent();
        fields.Add(CrimsonTheme.Label(title, CrimsonTheme.Title));
        fields.Add(CrimsonTheme.Label(detail, CrimsonTheme.Body, muted: true));
        fields.Add(Rule());
        split.Controls.Add(content, 1, 0);
        return fields;
    }

    internal static void StyleToolbar(FlowLayoutPanel bar)
    {
        bar.Padding = new Padding(CrimsonTheme.Gap, CrimsonTheme.Unit, CrimsonTheme.Unit, CrimsonTheme.Unit);
        bar.Margin = new Padding(0, 0, 0, CrimsonTheme.Gap);
        bar.WrapContents = true;
        CrimsonTheme.WithSurface(bar, Surface.Raised);
    }

    internal static Panel Rule(Surface surface = Surface.Divider, int height = 1)
    {
        var rule = new Panel { Height = height, Dock = DockStyle.Top, TabStop = false };
        CrimsonTheme.WithSurface(rule, surface);
        return rule;
    }

    internal static void BindThemeButton(SimpleButton button, Control owner, ToolTip? tooltip = null)
    {
        void Update()
        {
            var title = CrimsonTheme.IsDark ? "Açık temaya geç" : "Koyu temaya geç";
            button.Text = tooltip is null ? title : string.Empty;
            button.AccessibleName = title;
            tooltip?.SetToolTip(button, title);
            CrimsonTheme.WithButton(button, icon: CrimsonTheme.IsDark ? "sun" : "moon");
        }
        button.Click += (_, _) =>
        {
            try { DesktopAppearance.Current.SetDark(!CrimsonTheme.IsDark); }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
            { StaffUi.Note(owner, "Tema tercihi kaydedilemedi."); }
        };
        CrimsonTheme.Changed += Update;
        button.Disposed += (_, _) => CrimsonTheme.Changed -= Update;
        Update();
    }

    internal static Control DocumentSummary(string number, string state, string detail, string? total = null)
    {
        var shell = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = total is null ? 1 : 2, RowCount = 1,
            Margin = new Padding(0, 0, 0, CrimsonTheme.Gap), Padding = new Padding(14, 8, 12, 7) };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        if (total is not null) shell.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        CrimsonTheme.WithCard(shell);
        var info = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        info.Add(DocumentReference(number));
        var badge = CrimsonTheme.Label(CrimsonTheme.Symbol(CrimsonTheme.StatusTone(state)) + " " + state, CrimsonTheme.Strong);
        badge.AccessibleName = state;
        CrimsonTheme.SetTone(badge, CrimsonTheme.StatusTone(state));
        var description = CrimsonTheme.Label(detail, CrimsonTheme.Caption, muted: true);
        info.Add(badge);
        info.Add(description);
        shell.Controls.Add(info, 0, 0);
        if (total is not null)
        {
            var amount = CrimsonTheme.Label(total, CrimsonTheme.Metric);
            amount.AutoSizeMode = LabelAutoSizeMode.Default;
            amount.Margin = new Padding(CrimsonTheme.Gap, 8, 0, 0);
            shell.Controls.Add(amount, 1, 0);
        }
        return shell;
    }

    internal static string CompactReference(string number) => number.Length > 18 ? $"{number[..7]}…{number[^6..]}" : number;

    internal static Control DocumentReference(string number)
    {
        var title = CrimsonTheme.Label(CompactReference(number), CrimsonTheme.Section);
        title.AccessibleName = number;
        if (number.Length <= 18) return title;

        var panel = new TableLayoutPanel { AutoSize = true, ColumnCount = 1 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Add(title);
        var toggle = StaffUi.Button("Tam numarayı göster");
        var focus = new TextEdit { Text = number, AccessibleName = "Tam belge numarası", Visible = false };
        focus.Properties.ReadOnly = true;
        toggle.Click += (_, _) =>
        {
            focus.Visible = !focus.Visible;
            toggle.Text = focus.Visible ? "Tam numarayı gizle" : "Tam numarayı göster";
            toggle.AccessibleName = toggle.Text;
            if (focus.Visible)
            {
                focus.Focus();
                focus.SelectAll();
            }
        };
        panel.Add(toggle);
        panel.Add(focus);
        return panel;
    }

    internal static DateEdit DateInput(string label, bool optional = false)
    {
        var editor = new DateEdit { AccessibleName = label, Width = 120 };
        editor.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
        editor.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        editor.Properties.MaskSettings.Set("mask", "dd.MM.yyyy");
        editor.Properties.NullValuePrompt = label;
        editor.Properties.AllowNullInput = optional ? DevExpress.Utils.DefaultBoolean.True : DevExpress.Utils.DefaultBoolean.False;
        return editor;
    }

    internal static LabelControl Section(string text, string? accessible = null)
    {
        var label = CrimsonTheme.Label(text, CrimsonTheme.Section);
        if (accessible is not null) label.AccessibleName = accessible;
        return label;
    }

    internal static void Status(LabelControl label, string text, Tone tone = Tone.Neutral)
    {
        label.Text = text;
        label.AccessibleName = text;
        CrimsonTheme.SetTone(label, tone);
    }

    internal static void PasswordToggle(TableLayoutPanel layout, params TextEdit[] fields)
    {
        var toggle = new CheckEdit { Text = "Şifreyi göster", AccessibleName = "Şifreyi göster" };
        toggle.CheckedChanged += (_, _) =>
        {
            foreach (var field in fields) field.Properties.UseSystemPasswordChar = !toggle.Checked;
        };
        layout.Add(toggle);
    }
}

internal sealed class AppearanceForm : CrimsonForm
{
    internal AppearanceForm()
    {
        Text = "Görünüm";
        ClientSize = new Size(470, 250);
        StartPosition = FormStartPosition.CenterParent;
        var layout = StaffUi.Layout(this);
        StaffUi.Heading(layout, Text);
        var dark = new CheckEdit { Text = "Premium koyu tema", AccessibleName = "Premium koyu tema", Checked = CrimsonTheme.IsDark };
        layout.Add(dark);
        layout.Add(CrimsonTheme.Label("Bu tercih yalnızca bu bilgisayarda saklanır.", muted: true));
        var status = CrimsonTheme.Label("");
        layout.Add(status);
        var actions = StaffUi.Actions(layout);
        var save = StaffUi.Button("Kaydet", primary: true);
        save.Click += (_, _) =>
        {
            try { DesktopAppearance.Current.SetDark(dark.Checked); DialogResult = DialogResult.OK; }
            catch (Exception) { DesktopLayout.Status(status, "Görünüm ayarı kaydedilemedi.", Tone.Danger); }
        };
        var cancel = StaffUi.Button("Vazgeç");
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.AddRange([save, cancel]);
        AcceptButton = save;
        CancelButton = cancel;
    }
}
