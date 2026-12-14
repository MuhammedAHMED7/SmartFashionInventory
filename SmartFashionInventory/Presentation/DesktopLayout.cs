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
        brand.Padding = new Padding(CrimsonTheme.Gutter + CrimsonTheme.Gap, 44, CrimsonTheme.Gutter, CrimsonTheme.Gutter);
        var mark = new BrandMark(68, CrimsonTheme.Champagne) { Dock = DockStyle.None, Anchor = AnchorStyles.Left };
        brand.Add(mark);
        mark.Dock = DockStyle.None;
        static string EntryName(string name) => name == DesktopPreferences.ApplicationName ? "SmartFashion\nInventory" : name;
        var name = CrimsonTheme.Label(EntryName(DesktopAppearance.Current.Preferences.StoreName), CrimsonTheme.Brand);
        brand.Add(name);
        brand.Add(CrimsonTheme.Label("Mağaza ve stok yönetimi", CrimsonTheme.Body, muted: true));
        void UpdateBrand()
        {
            name.Text = EntryName(DesktopAppearance.Current.Preferences.StoreName);
            mark.Reload();
        }
        var settings = DesktopAppearance.Current;
        settings.BrandingChanged += UpdateBrand;
        form.Disposed += (_, _) => settings.BrandingChanged -= UpdateBrand;
        split.Controls.Add(identity, 0, 0);

        var content = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        CrimsonTheme.WithSurface(content, Surface.Card);
        var fields = StaffUi.Layout(content);
        fields.Padding = new Padding(30, 26, 30, CrimsonTheme.Gutter);
        fields.Add(CrimsonTheme.Label(title, CrimsonTheme.Title));
        fields.Add(CrimsonTheme.Label(detail, CrimsonTheme.Body, muted: true));
        split.Controls.Add(content, 1, 0);
        return fields;
    }

    internal static Control DocumentSummary(string number, string state, string detail, string? total = null)
    {
        var shell = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = total is null ? 1 : 2, RowCount = 1,
            Margin = new Padding(0, 0, 0, CrimsonTheme.Gap), Padding = new Padding(14, 8, 12, 7) };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        if (total is not null) shell.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        CrimsonTheme.WithSurface(shell, Surface.Card);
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
        label.AccessibleDescription = text;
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
        Text = "Görünüm ve Mağaza";
        ClientSize = new Size(485, 322);
        StartPosition = FormStartPosition.CenterParent;
        var layout = StaffUi.Layout(this);
        StaffUi.Heading(layout, Text);
        var settings = DesktopAppearance.Current;
        var name = StaffUi.Field(layout, "Mağaza adı", max: 48);
        name.Text = settings.Preferences.StoreName;
        var logoStatus = CrimsonTheme.Label(settings.HasLogo ? "Mağaza logosu kullanılıyor." : "Uygulama simgesi kullanılıyor.", muted: true);
        layout.Add(logoStatus);
        var chooser = StaffUi.Actions(layout);
        string? selected = null;
        var remove = false;
        var choose = StaffUi.Button("Logo Seç");
        choose.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Filter = "PNG / JPEG|*.png;*.jpg;*.jpeg", CheckFileExists = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            selected = dialog.FileName;
            remove = false;
            logoStatus.Text = "Yeni logo seçildi.";
        };
        var reset = StaffUi.Button("Varsayılan Logo");
        reset.Click += (_, _) => { selected = null; remove = true; logoStatus.Text = "Uygulama simgesi kullanılacak."; };
        chooser.Controls.AddRange([choose, reset]);
        var status = CrimsonTheme.Label("", muted: true);
        layout.Add(status);
        var buttons = StaffUi.Actions(layout);
        var save = StaffUi.Button("Kaydet", primary: true);
        save.Click += (_, _) =>
        {
            try { settings.SetBrand(name.Text, selected, remove); DialogResult = DialogResult.OK; }
            catch (ArgumentException error) { DesktopLayout.Status(status, error.Message, Tone.Warning); }
            catch (Exception) { DesktopLayout.Status(status, "Görünüm ayarları kaydedilemedi.", Tone.Danger); }
        };
        var cancel = StaffUi.Button("Vazgeç");
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.AddRange([save, cancel]);
        AcceptButton = save;
        CancelButton = cancel;
    }
}
