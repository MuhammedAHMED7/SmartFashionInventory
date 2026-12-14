using System.ComponentModel;
using System.Runtime.CompilerServices;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace SmartFashionInventory.Presentation;

internal enum Surface { Canvas, Card, Raised, Sidebar }
internal enum Tone { Neutral, Info, Success, Warning, Danger }

internal sealed record CrimsonPalette(Color Canvas, Color Card, Color Raised, Color Border, Color Text, Color Muted,
    Color Sidebar, Color Selected, Color SuccessInk, Color WarningInk, Color InfoInk, Color DangerInk);

internal static class CrimsonTheme
{
    internal static readonly Color Ink = Hex(0x111318);
    internal static readonly Color Crimson = Hex(0xB91C35);
    internal static readonly Color Red = Hex(0xD92D42);
    internal static readonly Color Maroon = Hex(0x7D1528);
    internal static readonly Color Champagne = Hex(0xD7B08A);
    internal static readonly Color Success = Hex(0x14866D);
    internal static readonly Color Warning = Hex(0xAD6500);
    internal static readonly Color Info = Hex(0x245B9C);
    internal static readonly Color SidebarText = Hex(0xF3F5F8);
    internal static readonly Color SidebarMuted = Hex(0xAAB2C0);
    internal static readonly Color SidebarSelected = Hex(0x3B2430);
    internal static readonly Color SidebarHover = Hex(0x262932);
    internal static readonly Font Caption = new("Segoe UI", 9f);
    internal static readonly Font Body = new("Segoe UI", 10f);
    internal static readonly Font Strong = new("Segoe UI", 10f, FontStyle.Bold);
    internal static readonly Font Section = new("Segoe UI", 14f, FontStyle.Bold);
    internal static readonly Font Title = new("Segoe UI", 21f, FontStyle.Bold);
    internal static readonly Font Metric = new("Segoe UI", 22f, FontStyle.Bold);
    internal static readonly Font Brand = new("Segoe UI", 24f, FontStyle.Bold);
    internal const int Gap = 8, Gutter = 20, IconSize = 20, RowHeight = 36, ActionHeight = 38;
    internal const int SidebarWidth = 232, CompactSidebarWidth = 68;
    private static readonly CrimsonPalette Light = new(Hex(0xF6F7F9), Color.White, Hex(0xEEF1F5), Hex(0xDCE1E8), Hex(0x20242C),
        Hex(0x596477), Ink, Hex(0xF6E4E8), Hex(0x0F6F59), Hex(0x865000), Info, Crimson);
    private static readonly CrimsonPalette Dark = new(Hex(0x17191F), Hex(0x23262E), Hex(0x2B3039), Hex(0x363D48), SidebarText,
        SidebarMuted, Hex(0x0C0D10), SidebarSelected, Hex(0x72D1B5), Hex(0xF4BC6A), Hex(0xA6CBFF), Hex(0xFF9BAB));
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
        foreach (Control child in control.Controls)
            Refresh(child);
    }

    private static void Style(Control control)
    {
        var p = Palette;
        var style = Styles.GetOrCreateValue(control);
        var surface = style.Surface ?? ParentSurface(control.Parent);
        var back = surface switch { Surface.Card => p.Card, Surface.Raised => p.Raised, Surface.Sidebar => p.Sidebar, _ => p.Canvas };
        var fore = surface == Surface.Sidebar ? SidebarText : p.Text;
        var subdued = surface == Surface.Sidebar ? SidebarMuted : p.Muted;
        switch (control)
        {
            case SimpleButton button:
                StyleButton(button, style, p);
                break;
            case LabelControl label:
                label.Appearance.ForeColor = style.Tone switch
                {
                    Tone.Success => p.SuccessInk, Tone.Warning => p.WarningInk, Tone.Info => p.InfoInk, Tone.Danger => p.DangerInk,
                    _ => style.Muted ? subdued : fore
                };
                label.Appearance.Options.UseForeColor = true;
                break;
            case BaseEdit edit:
                edit.Properties.Appearance.ForeColor = p.Text;
                edit.Properties.Appearance.BackColor = p.Card;
                edit.Properties.AppearanceFocused.ForeColor = p.Text;
                edit.Properties.AppearanceFocused.BackColor = p.Card;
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
        button.Appearance.Font = style.Primary || style.Selected ? Strong : Body;
        var back = style.Rail ? style.Selected ? SidebarSelected : p.Sidebar : style.Primary ? Crimson : p.Card;
        var fore = style.Rail || style.Primary ? Color.White : p.Text;
        Paint(button.Appearance, back, fore);
        Paint(button.AppearanceHovered, style.Rail ? SidebarHover : style.Primary ? Maroon : p.Raised, fore);
        Paint(button.AppearancePressed, style.Rail ? SidebarSelected : style.Primary ? Maroon : p.Selected, fore);
        Paint(button.AppearanceDisabled, style.Rail ? p.Sidebar : p.Raised, style.Rail ? SidebarMuted : p.Muted);
        if (style.Rail) button.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        button.ShowFocusRectangle = DefaultBoolean.True;
        if (style.Icon is not null)
        {
            button.ImageOptions.SvgImage = CrimsonIcons.Image(style.Icon, fore);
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

    private static void Grid(GridView view)
    {
        var p = Palette;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.RowHeight = Pixels(view.GridControl, RowHeight);
        view.ColumnPanelRowHeight = Pixels(view.GridControl, RowHeight);
        view.Appearance.HeaderPanel.Font = Strong;
        Paint(view.Appearance.HeaderPanel, p.Raised, p.Text);
        Paint(view.Appearance.Row, p.Card, p.Text);
        Paint(view.Appearance.EvenRow, p.Canvas, p.Text);
        Paint(view.Appearance.FocusedRow, p.Selected, p.Text);
        Paint(view.Appearance.FocusedCell, p.Selected, p.Text);
        Paint(view.Appearance.Empty, p.Card, p.Muted);
        if (Grids.TryGetValue(view, out _)) return;
        Grids.Add(view, new object());
        view.OptionsView.ShowIndicator = false;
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
                "LowStock" => e.CellValue is true ? Tone.Danger : Tone.Success,
                "Active" => e.CellValue is true ? Tone.Success : Tone.Warning,
                _ => StatusTone(e.DisplayText)
            };
            var label = e.Column.FieldName switch
            {
                "LowStock" => e.CellValue is true ? "Kritik" : "Normal",
                "Active" => e.CellValue is true ? "Aktif" : "Pasif",
                _ => view.GetRowCellDisplayText(e.RowHandle, e.Column)
            };
            if (!string.IsNullOrEmpty(label)) e.DisplayText = Symbol(tone) + "  " + label;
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
                "LowStock" when e.CellValue is true => Tone.Danger,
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
            var type = Nullable.GetUnderlyingType(column.ColumnType ?? typeof(object)) ?? column.ColumnType;
            if (type == typeof(int) || type == typeof(long) || type == typeof(decimal))
            {
                column.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
                column.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
            }
            else if (type == typeof(DateTime) || type == typeof(DateTimeOffset))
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

    public CrimsonForm()
    {
        Font = CrimsonTheme.Body;
        AutoScaleMode = AutoScaleMode.Dpi;
    }

    protected override void OnLoad(EventArgs e)
    {
        if (LicenseManager.UsageMode != LicenseUsageMode.Designtime && !DesignMode)
        {
            _followingTheme = true;
            CrimsonTheme.Changed += RefreshAppearance;
            RefreshAppearance();
        }
        if (TopLevel && !DesignMode)
        {
            var area = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, Math.Max(1, area.Width - 12)),
                Math.Min(MinimumSize.Height, Math.Max(1, area.Height - 12)));
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        }
        base.OnLoad(e);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (_followingTheme) RefreshAppearance();
    }

    protected Form DialogOwner => TopLevel ? this : Parent?.FindForm() ?? this;

    protected virtual void RefreshAppearance() => CrimsonTheme.Refresh(this);

    protected override void Dispose(bool disposing)
    {
        if (disposing && _followingTheme) CrimsonTheme.Changed -= RefreshAppearance;
        base.Dispose(disposing);
    }
}
