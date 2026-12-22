using System.IO;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.IdentityUi;

internal sealed class PersonalSettings : Panel
{
    internal PersonalSettings(StaffProfile profile, Func<Task> password, Action logout, Action<bool> inbox,
        Action? store, Action saved)
    {
        AutoScroll = true;
        var grid = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, RowCount = 3,
            AutoSize = true, Padding = new Padding(12), MinimumSize = new Size(720, 0) };
        grid.ColumnStyles.Add(new(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new(SizeType.Percent, 50));
        Controls.Add(grid);
        var theme = new ComboBoxEdit { AccessibleName = "Tema", Width = 205 };
        theme.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        theme.Properties.Items.AddRange(new[] { "Açık tema", "Koyu tema" });
        var compact = Option("Dar menüyle başlat");
        var large = Option("Menü ve tablo yazılarını büyüt");
        var toast = Option("Yeni bildirimleri açılır uyarıyla göster");
        var status = CrimsonTheme.Label("", muted: true);
        var desktop = DesktopAppearance.Current;
        void LoadPreferences()
        {
            var prefs = desktop.Preferences;
            theme.SelectedIndex = prefs.Dark ? 1 : 0;
            compact.Checked = prefs.Compact;
            large.Checked = prefs.LargeText;
            toast.Checked = prefs.Toasts;
        }
        LoadPreferences();
        VisibleChanged += (_, _) => { if (Visible) { LoadPreferences(); status.Text = ""; } };
        void SyncTheme() => theme.SelectedIndex = CrimsonTheme.IsDark ? 1 : 0;
        CrimsonTheme.Changed += SyncTheme;
        Disposed += (_, _) => CrimsonTheme.Changed -= SyncTheme;

        Control Sample(int mode)
        {
            var tile = new HomeAction(mode==0?"Açık temayı seç":"Koyu temayı seç",paint:(g,r,hot)=>{
                var p=CrimsonTheme.Palette;
                var card=mode==0?Color.FromArgb(255,249,240):Color.FromArgb(39,37,38);
                var ink=mode==0?Color.FromArgb(45,39,33):CrimsonTheme.Ivory;
                HomePaint.Box(g,r,card,hot||theme.SelectedIndex==mode?Studio.Accent:p.Border,10);
                HomePaint.Box(g,new(9,9,23,r.Height-18),Color.FromArgb(23,22,22),p.Border,5);
                HomePaint.Box(g,new(12,19,17,9),CrimsonTheme.Crimson,CrimsonTheme.Crimson,3);
                for(int i=0;i<3;i++) HomePaint.Box(g,new(40+i*31,11,26,20),Studio.Tint(ink,card,12),card,4);
                HomePaint.Text(g,(theme.SelectedIndex==mode?"✓  ":"")+(mode==0?"Açık":"Koyu"),CrimsonTheme.Strong,ink,new(39,33,r.Width-40,r.Height-37));
            }) { Size = new Size(147,73) };
            theme.SelectedIndexChanged+=(_,_)=>tile.Invalidate();
            tile.Click+=(_,_)=>theme.SelectedIndex=mode;
            return tile;
        }
        grid.Controls.Add(Section("Görünüm", Row(Sample(0), Sample(1)),theme, compact, large), 0, 0);
        var sites = string.Join(" • ", profile.Locations.Select(l => l.Name));
        grid.Controls.Add(Section("Hesap ve Güvenlik", TextLine(profile.DisplayName + "  ·  " + profile.Role.Name),
            TextLine(sites.Length == 0 ? "Konum atanmamış" : sites),
            Row(Command("Şifreyi Değiştir", async () => await password()), Command("Oturumu Kapat", logout))), 1, 0);
        grid.Controls.Add(Section("Bildirimler", toast,
            Row(Command("Okunmamış", () => inbox(false)), Command("Okunmuş", () => inbox(true)))), 0, 1);
        var links = Row(Command("Kullanım Kılavuzu", Guide));
        if (store != null) links.Controls.Add(Command("Mağaza Ayarları", store));
        grid.Controls.Add(Section("Uygulama Bilgileri", TextLine("SmartFashionInventory Pro  ·  " +
            typeof(PersonalSettings).Assembly.GetName().Version?.ToString(3)), links), 1, 1);
        var save = Command("Ayarları Kaydet", () =>
        {
            try
            {
                desktop.Update(desktop.Preferences with { Dark = theme.SelectedIndex == 1, Compact = compact.Checked,
                    LargeText = large.Checked, Toasts = toast.Checked });
                saved();
                DesktopLayout.Status(status, "Bu cihazdaki tercihler kaydedildi.", Tone.Success);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { DesktopLayout.Status(status, "Tercihler kaydedilemedi. Dosya erişimini kontrol edin.", Tone.Danger); }
        });
        CrimsonTheme.WithButton(save, primary: true, icon: "settings");
        status.Margin = new Padding(12, 10, 0, 0);
        var footer = Row(save, status);
        grid.Controls.Add(footer, 0, 2);
        grid.SetColumnSpan(footer, 2);
    }

    private void Guide()
    {
        using var reader = new StreamReader(typeof(PersonalSettings).Assembly.GetManifestResourceStream("StaffGuide")!);
        using var dialog = new CrimsonForm { Text = "Kullanım Kılavuzu", Size = new Size(680, 550),
            StartPosition = FormStartPosition.CenterParent };
        var text = new MemoEdit { Dock = DockStyle.Fill, ReadOnly = true, Text = reader.ReadToEnd().Replace("#", "") };
        text.Properties.Appearance.Font = CrimsonTheme.Body;
        dialog.Controls.Add(text);
        dialog.ShowDialog(FindForm());
    }

    private static CheckEdit Option(string text) => new() { Text = text, AccessibleName = text, Width = 315 };
    private static LabelControl TextLine(string s) => new() { Text = s, Dock = DockStyle.Top,
        AutoSizeMode = LabelAutoSizeMode.Vertical, MinimumSize = new Size(240, 24) };

    private static SimpleButton Command(string label, Action action)
    {
        var button = StaffUi.Button(label);
        button.Click += (_, _) => action();
        return button;
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
        row.Controls.AddRange(controls);
        return row;
    }

    private static Control Section(string title, params Control[] inputs)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1,
            Padding = new Padding(16), Margin = new Padding(6) };
        CrimsonTheme.WithCard(panel);
        var heading = CrimsonTheme.Label(title, CrimsonTheme.Section);
        heading.Margin = new Padding(3, 0, 3, 14);
        panel.Controls.Add(heading);
        panel.Controls.AddRange(inputs);
        return panel;
    }
}
