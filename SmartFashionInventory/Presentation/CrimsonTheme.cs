using System.ComponentModel;
using System.Runtime.CompilerServices;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace SmartFashionInventory.Presentation;

internal enum Surface { Canvas, Card, Raised, Sidebar, Wine, Divider }
internal enum Tone { Neutral, Info, Success, Warning, Danger }

internal sealed record CrimsonPalette(Color Canvas, Color Card, Color Raised, Color Border, Color Text, Color Muted,
    Color Sidebar, Color Selected, Color Focus, Color Outline, Color SuccessInk, Color WarningInk, Color InfoInk, Color DangerInk);

internal static class CrimsonTheme
{
    internal static readonly Color Ink = Hex(0x111111);
    internal static readonly Color RichBlack = Hex(0x1C1C1E);
    internal static readonly Color Crimson = Hex(0xB91C35);
    internal static readonly Color Maroon = Hex(0x80152A);
    internal static readonly Color Cream = Hex(0xF5F0E8);
    internal static readonly Color Ivory = Hex(0xFFF9F0);
    internal static readonly Color Beige = Hex(0xE8DECF);
    internal static readonly Color Champagne = Hex(0xC6A477);
    internal static readonly Color Charcoal = Hex(0x24211F);
    internal static readonly Color SidebarText = Ivory;
    internal static readonly Color SidebarMuted = Hex(0xC5B8AA);
    internal static readonly Color SidebarSelected = Maroon;
    internal static readonly Color SidebarHover = Hex(0x383032);
    private static readonly Font LargeBody = new("Segoe UI", 11f);
    private static readonly Font LargeStrong = new("Segoe UI", 11f, FontStyle.Bold);
    internal static readonly Font Caption = new("Segoe UI", 9f);
    internal static readonly Font Body = new("Segoe UI", 10f);
    internal static readonly Font Strong = new("Segoe UI", 10f, FontStyle.Bold);
    internal static readonly Font Section = new("Segoe UI", 14f, FontStyle.Bold);
    internal static readonly Font Title = new("Segoe UI", 21f, FontStyle.Bold);
    internal static readonly Font Metric = new("Segoe UI", 22f, FontStyle.Bold);
    internal static readonly Font Brand = new("Georgia", 21f, FontStyle.Regular);
    internal const int Unit = 4, Gap = 8, SectionGap = 16, Gutter = 20;
    internal const int IconSize = 18, RowHeight = 34, ActionHeight = 38;
    internal const int SidebarWidth = 242, CompactSidebarWidth = 68;
    private static readonly CrimsonPalette Light = new(Cream, Hex(0xFFFCF7), Hex(0xF4ECE1), Hex(0xE6DCCF), Charcoal,
        Hex(0x655B54), Hex(0x141416), Hex(0xFBE6E8), Maroon, Hex(0x827062),
        Hex(0x13634E), Hex(0x774705), Hex(0x245789), Hex(0x8E2134));
    private static readonly CrimsonPalette Dark = new(Hex(0x121214), Hex(0x1E1E21), Hex(0x2B292A), Hex(0x433E3F), Ivory,
        SidebarMuted, Hex(0x141416), Hex(0x4C232D), Champagne, Hex(0x9C8777),
        Hex(0x85D5B7), Hex(0xF4C078), Hex(0xAACDF4), Hex(0xFFAAB5));
    private static readonly ConditionalWeakTable<Control, DesignStyle> Styles = new();
    private static readonly ConditionalWeakTable<GridView, object> Grids = new();

    internal static bool IsDark { get; private set; }
    internal static CrimsonPalette Palette => IsDark ? Dark : Light;
    internal static event Action? Changed;

    internal static void Apply(bool dark)
    {
        IsDark = dark;
        UserLookAndFeel.Default.SetSkinStyle(dark ? SkinStyle.Office2019Black : SkinStyle.WXI);
        Changed?.Invoke();
    }

    internal static int Pixels(Control control, int logical) => (int)Math.Round(logical * control.DeviceDpi / 96d);
    private static Color Hex(int color) => Color.FromArgb(color | unchecked((int)0xFF000000));

    internal static void WithSurface(Control control, Surface surface)
    {
        Styles.GetOrCreateValue(control).Surface = surface;
        Refresh(control);
    }

    internal static void WithCard(Panel panel)
    {
        WithSurface(panel, Surface.Card);
        Studio.Corners(panel);
        panel.Paint += (_, args) =>
        {
            if (panel.ClientSize.Width < 2 || panel.ClientSize.Height < 2) return;
            using var border = new Pen(Palette.Border);
            args.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var radius=Math.Min(Pixels(panel,14),Math.Min(panel.Width,panel.Height)/2);
            args.Graphics.DrawRoundedRectangle(border,new Rectangle(0,0,panel.Width-1,panel.Height-1),new Size(radius,radius));
        };
    }

    internal static LabelControl Label(string text, Font? font = null, bool muted = false)
    {
        var label = new LabelControl { Text = text, AutoSizeMode = LabelAutoSizeMode.Vertical, AccessibleName = text };
        label.Appearance.Font = font ?? Body;
        Styles.GetOrCreateValue(label).Muted = muted;
        return label;
    }

    internal static void SetTone(LabelControl label, Tone tone)
    {
        Styles.GetOrCreateValue(label).Tone = tone;
        Style(label);
    }

    internal static void WithButton(SimpleButton button, bool primary = false, string? icon = null, bool rail = false)
    {
        var style = Styles.GetOrCreateValue(button);
        (style.Primary, style.Icon, style.Rail) = (primary, icon, rail);
        Style(button);
    }

    internal static string? ButtonIcon(SimpleButton b) => Styles.GetOrCreateValue(b).Icon;

    internal static void Select(SimpleButton button, bool selected)
    {
        Styles.GetOrCreateValue(button).Selected = selected;
        Style(button);
    }

    internal static void Refresh(Control control)
    {
        var style = Styles.GetOrCreateValue(control);
        if (!style.Observed && control is Panel or ContainerControl or GroupBox or DevExpress.XtraTab.XtraTabPage or DevExpress.XtraTab.XtraTabControl)
        {
            style.Observed = true;
            control.ControlAdded += (_, e) => { if (e.Control is { } added) Refresh(added); };
        }
        Style(control);
        control.Invalidate();
        foreach (Control child in control.Controls)
            Refresh(child);
    }

    private static void Style(Control control)
    {
        var p = Palette;
        var style = Styles.GetOrCreateValue(control);
        var surface = style.Surface ?? ParentSurface(control.Parent);
        var back = surface switch
        {
            Surface.Card => p.Card, Surface.Raised => p.Raised, Surface.Sidebar => p.Sidebar, Surface.Wine => Color.FromArgb(91,22,39),
            Surface.Divider => p.Border, _ => p.Canvas
        };
        var fore = (surface is Surface.Sidebar or Surface.Wine) ? SidebarText : p.Text;
        var subdued = (surface is Surface.Sidebar or Surface.Wine) ? SidebarMuted : p.Muted;
        switch (control)
        {
            case SimpleButton button:
                StyleButton(button, style, p);
                break;
            case LabelControl label:
                label.Appearance.ForeColor = (surface is Surface.Sidebar or Surface.Wine) && style.Tone == Tone.Success ? Dark.SuccessInk :
                    (surface is Surface.Sidebar or Surface.Wine) && style.Tone == Tone.Warning ? Dark.WarningInk : style.Tone switch
                {
                    Tone.Success => p.SuccessInk, Tone.Warning => p.WarningInk, Tone.Info => p.InfoInk, Tone.Danger => p.DangerInk,
                    _ => style.Muted ? subdued : fore
                };
                label.Appearance.Options.UseForeColor = true;
                break;
            case BaseEdit edit:
                Paint(edit.Properties.Appearance, p.Card, p.Text);
                Paint(edit.Properties.AppearanceFocused, p.Selected, p.Text);
                Paint(edit.Properties.AppearanceDisabled, p.Raised, p.Muted);
                Paint(edit.Properties.AppearanceReadOnly, p.Raised, p.Text);
                Outline(edit.Properties.Appearance, p.Outline);
                Outline(edit.Properties.AppearanceFocused, p.Focus);
                break;
            case DevExpress.XtraTab.XtraTabControl tabs:
                Paint(tabs.AppearancePage.Header, p.Raised, p.Muted);
                Paint(tabs.AppearancePage.HeaderActive, p.Card, p.Text);
                Paint(tabs.AppearancePage.HeaderHotTracked, p.Selected, p.Text);
                Paint(tabs.AppearancePage.PageClient, p.Card, p.Text);
                tabs.AppearancePage.HeaderActive.Font = Strong;
                break;
            case GridControl grid when grid.MainView is GridView view:
                Grid(view);
                break;
            case ChartControl chart:
                chart.BackColor = p.Card;
                if (chart.Diagram is XYDiagram diagram)
                {
                    diagram.DefaultPane.BackColor = p.Card;
                    diagram.AxisX.Label.TextColor = p.Muted;
                    diagram.AxisY.Label.TextColor = p.Muted;
                    diagram.AxisY.GridLines.Color = p.Border;
                    diagram.AxisX.Color = diagram.AxisY.Color = p.Outline;
                    diagram.DefaultPane.BorderVisible = false;
                }
                foreach (Series series in chart.Series)
                    if (series.View is SeriesViewBase viewStyle) viewStyle.Color = IsDark ? Champagne : Crimson;
                break;
            case XtraForm form:
                form.Appearance.BackColor = back;
                form.Appearance.ForeColor = fore;
                form.Appearance.Options.UseBackColor = form.Appearance.Options.UseForeColor = true;
                break;
            case Panel:
            case System.Windows.Forms.Label:
            case GroupBox:
            case DateTimePicker:
                control.BackColor = back;
                control.ForeColor = fore;
                break;
        }
    }

    private static Surface ParentSurface(Control? parent)
    {
        while (parent is not null)
        {
            if (Styles.TryGetValue(parent, out var style) && style.Surface is { } surface) return surface;
            parent = parent.Parent;
        }
        return Surface.Canvas;
    }

    private static void StyleButton(SimpleButton button, DesignStyle style, CrimsonPalette p)
    {
        var bold = style.Primary || style.Selected;
        button.Appearance.Font = style.Rail && DesktopAppearance.Current.Preferences.LargeText
            ? (bold ? LargeStrong : LargeBody) : (bold ? Strong : Body);
        var back = style.Rail ? style.Selected ? SidebarSelected : p.Sidebar : style.Primary ? Crimson : p.Card;
        var fore = style.Rail || style.Primary ? Ivory : p.Text;
        Paint(button.Appearance, back, fore);
        Paint(button.AppearanceHovered, style.Rail ? SidebarHover : style.Primary ? Maroon : p.Raised, fore);
        Paint(button.AppearancePressed, style.Rail ? SidebarSelected : style.Primary ? Maroon : p.Selected, fore);
        Paint(button.AppearanceDisabled, style.Rail ? p.Sidebar : p.Raised, style.Rail ? SidebarMuted : p.Muted);
        Outline(button.Appearance, style.Primary ? Crimson : p.Outline);
        Outline(button.AppearanceHovered, style.Rail ? Champagne : p.Focus);
        Outline(button.AppearancePressed, style.Rail ? Champagne : p.Focus);
        if (style.Rail) button.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        button.ShowFocusRectangle = DefaultBoolean.True;
        if (style.Icon is not null)
        {
            button.ImageOptions.SvgImage = CrimsonIcons.Image(style.Icon, style.Rail && style.Selected ? Champagne : fore);
            button.ImageOptions.SvgImageColorizationMode = SvgImageColorizationMode.None;
            button.ImageOptions.SvgImageSize = new Size(IconSize, IconSize);
            var iconOnly = string.IsNullOrEmpty(button.Text);
            button.ImageOptions.Location = iconOnly ? ImageLocation.MiddleCenter : ImageLocation.MiddleLeft;
            button.ImageOptions.ImageToTextAlignment = iconOnly ? ImageAlignToText.None : ImageAlignToText.LeftCenter;
            button.ImageOptions.ImageToTextIndent = iconOnly ? 0 : Gap;
        }
    }

    private static void Paint(AppearanceObject appearance, Color background, Color foreground)
    {
        appearance.BackColor = background;
        appearance.ForeColor = foreground;
        appearance.Options.UseBackColor = appearance.Options.UseForeColor = true;
    }

    private static void Outline(AppearanceObject appearance, Color color)
    {
        appearance.BorderColor = color;
        appearance.Options.UseBorderColor = true;
    }

    private static void Grid(GridView view)
    {
        var p = Palette;
        view.OptionsView.EnableAppearanceEvenRow = true;
        var large = DesktopAppearance.Current.Preferences.LargeText;
        view.RowHeight = Pixels(view.GridControl, view.Columns["HasImage"] != null ? 64 : large ? 52 : 46);
        view.Appearance.Row.Font = large ? LargeBody : Body;
        view.Appearance.EvenRow.Font = view.Appearance.Row.Font;
        view.ColumnPanelRowHeight = Pixels(view.GridControl, 40);
        view.Appearance.HeaderPanel.Font = Strong;
        Paint(view.Appearance.HeaderPanel, p.Raised, p.Text);
        Paint(view.Appearance.Row, p.Card, p.Text);
        Paint(view.Appearance.EvenRow, p.Card, p.Text);
        Paint(view.Appearance.FocusedRow, p.Selected, p.Text);
        Paint(view.Appearance.FocusedCell, p.Selected, p.Text);
        Paint(view.Appearance.HideSelectionRow, p.Selected, p.Text);
        Paint(view.Appearance.Empty, p.Card, p.Muted);
        Outline(view.Appearance.FocusedRow, p.Focus);
        view.Appearance.HorzLine.BackColor = p.Border;
        view.Appearance.HorzLine.Options.UseBackColor = true;
        if (Grids.TryGetValue(view, out _)) return;
        Grids.Add(view, new object());
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        view.OptionsMenu.EnableColumnMenu = true;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.OptionsFind.ShowClearButton = true;
        view.OptionsFind.ShowCloseButton = true;
        view.RowCountChanged += (_, _) => FormatColumns(view);
        view.CustomDrawCell += (_, e) =>
        {
            if (e.Column.FieldName is not ("Status" or "State" or "Level" or "Read" or "LowStock" or "Active")) return;
            var tone = e.Column.FieldName switch
            {
                "LowStock" => e.CellValue is null ? Tone.Neutral : e.CellValue is true ? Tone.Danger : Tone.Success,
                "Active" => e.CellValue is true ? Tone.Success : Tone.Warning,
                _ => StatusTone(e.DisplayText)
            };
            var label = e.Column.FieldName switch
            {
                "LowStock" => e.CellValue is null ? "—" : e.CellValue is true ? "Kritik" : "Normal",
                "Active" => e.CellValue is true ? "Aktif" : "Pasif",
                _ => view.GetRowCellDisplayText(e.RowHandle, e.Column)
            };
            if(string.IsNullOrEmpty(label)) return;
            var p=Palette;
            var ink=tone switch { Tone.Success=>p.SuccessInk,Tone.Warning=>p.WarningInk,Tone.Danger=>p.DangerInk,_=>p.InfoInk };
            var chip=Symbol(tone)+"  "+label;
            var width=TextRenderer.MeasureText(e.Graphics,chip,Caption).Width+14;
            if (width>e.Bounds.Width-4 || e.Bounds.Height<28) { e.DisplayText=label;return; }
            e.Appearance.DrawBackground(e.Cache,e.Bounds);
            Studio.Chip(e.Graphics,new Rectangle(e.Bounds.X+3,e.Bounds.Y+(e.Bounds.Height-26)/2,width,26),chip,ink,Caption);
            e.Handled=true;
        };
        view.CustomDrawEmptyForeground += (_, e) =>
        {
            TextRenderer.DrawText(e.Graphics, "Gösterilecek kayıt yok", Body, e.Bounds, Palette.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.Handled = true;
        };
        view.RowCellStyle += (_, e) =>
        {
            var field = e.Column.FieldName;
            if (field is not ("Status" or "State" or "Level" or "Read" or "LowStock" or "Active")) return;
            var tone = field switch
            {
                "LowStock" => e.CellValue is null ? Tone.Neutral : e.CellValue is true ? Tone.Danger : Tone.Success,
                "Active" => e.CellValue is true ? Tone.Success : Tone.Warning,
                _ => StatusTone(e.CellValue?.ToString())
            };
            e.Appearance.ForeColor = tone switch
            {
                Tone.Success => Palette.SuccessInk, Tone.Warning => Palette.WarningInk, Tone.Danger => Palette.DangerInk, _ => Palette.InfoInk
            };
            e.Appearance.Font = Strong;
        };
        FormatColumns(view);
    }

    private static void FormatColumns(GridView view)
    {
        foreach (DevExpress.XtraGrid.Columns.GridColumn column in view.Columns)
        {
            if (column.FieldName == "LowStock" && column.ColumnEdit is null)
            {
                var status = new DevExpress.XtraEditors.Repository.RepositoryItemTextEdit();
                view.GridControl.RepositoryItems.Add(status);
                column.ColumnEdit = status;
            }
            var type = Nullable.GetUnderlyingType(column.ColumnType ?? typeof(object)) ?? column.ColumnType;
            if (type == typeof(int) || type == typeof(long) || type == typeof(decimal))
            {
                column.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
                column.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
            }
            else if ((type == typeof(DateTime) || type == typeof(DateTimeOffset)) &&
                string.IsNullOrEmpty(column.DisplayFormat.FormatString))
            {
                column.DisplayFormat.FormatType = FormatType.DateTime;
                column.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
            }
        }
    }

    internal static string Symbol(Tone tone) => tone switch
    {
        Tone.Success => "✓", Tone.Warning => "!", Tone.Danger => "×", _ => "•"
    };

    internal static Tone StatusTone(string? label)
    {
        if (label is null) return Tone.Neutral;
        if (label.Contains("Kritik", StringComparison.OrdinalIgnoreCase) || label.Contains("Redded", StringComparison.OrdinalIgnoreCase)
            || label.Contains("İptal", StringComparison.OrdinalIgnoreCase)) return Tone.Danger;
        if (label.Contains("Bekli", StringComparison.OrdinalIgnoreCase) || label.Contains("Kısmi", StringComparison.OrdinalIgnoreCase)
            || label.Contains("Uyarı", StringComparison.OrdinalIgnoreCase)) return Tone.Warning;
        if (label.Contains("Tamam", StringComparison.OrdinalIgnoreCase) || label.Contains("Onaylandı", StringComparison.OrdinalIgnoreCase)
            || label is "Aktif" or "Başarılı") return Tone.Success;
        return Tone.Info;
    }

    private sealed class DesignStyle
    {
        internal Surface? Surface;
        internal Tone Tone;
        internal bool Muted, Primary, Rail, Selected, Observed;
        internal string? Icon;
    }
}

public class CrimsonForm : XtraForm
{
    private bool _followingTheme;
    private static readonly Lazy<Icon> ApplicationMark = new(() =>
    {
        using var stream = typeof(CrimsonForm).Assembly.GetManifestResourceStream("Crimson.ico")!;
        return new Icon(stream, 64, 64);
    });
    internal static Icon Mark => ApplicationMark.Value;

    public CrimsonForm()
    {
        Font = CrimsonTheme.Body;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
    }

    protected override void OnLoad(EventArgs e)
    {
        if (LicenseManager.UsageMode != LicenseUsageMode.Designtime && !DesignMode)
        {
            Icon = Mark;
            _followingTheme = true;
            CrimsonTheme.Changed += RefreshAppearance;
            RefreshAppearance();
        }
        if (TopLevel && !DesignMode) FitWorkingArea(Screen.FromControl(this).WorkingArea);
        base.OnLoad(e);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (_followingTheme)
        {
            if (TopLevel && WindowState == FormWindowState.Normal)
                FitWorkingArea(Screen.FromRectangle(e.SuggestedRectangle).WorkingArea);
            RefreshAppearance();
        }
    }

    private void FitWorkingArea(Rectangle area)
    {
        var available = new Size(Math.Max(1, area.Width - CrimsonTheme.Gap), Math.Max(1, area.Height - CrimsonTheme.Gap));
        MinimumSize = new Size(Math.Min(MinimumSize.Width, available.Width), Math.Min(MinimumSize.Height, available.Height));
        Size = new Size(Math.Min(Width, available.Width), Math.Min(Height, available.Height));
    }

    protected Form DialogOwner => TopLevel ? this : Parent?.FindForm() ?? this;

    protected virtual void RefreshAppearance() => CrimsonTheme.Refresh(this);

    protected override void Dispose(bool disposing)
    {
        if (disposing && _followingTheme) CrimsonTheme.Changed -= RefreshAppearance;
        base.Dispose(disposing);
    }
}
