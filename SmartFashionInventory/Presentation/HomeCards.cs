using System.Drawing.Drawing2D;
using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;

namespace SmartFashionInventory.Presentation;

internal static class HomePaint
{
    internal static readonly Font Greeting = new("Georgia", 22, FontStyle.Regular);
    internal static readonly Font Heading = new("Segoe UI", 13, FontStyle.Bold);
    internal static readonly Font Number = new("Segoe UI", 19, FontStyle.Bold);
    internal static Color Gold => CrimsonTheme.IsDark ? CrimsonTheme.Champagne : Color.FromArgb(130, 79, 26);

    internal static void Box(Graphics g, Rectangle rect, Color fill, Color border, int radius)
    {
        if (rect.Width < 4 || rect.Height < 4) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border);
        var frame = new RectangleF(rect.X + .5f, rect.Y + .5f, rect.Width - 1.2f, rect.Height - 1.2f);
        var size = new SizeF(radius, radius);
        g.FillRoundedRectangle(brush, frame, size);
        g.DrawRoundedRectangle(pen, frame, size);
    }

    internal static void Text(Graphics g, string value, Font font, Color color, Rectangle bounds,
        TextFormatFlags align = TextFormatFlags.Left)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        TextRenderer.DrawText(g, value, font, bounds, color, TextFormatFlags.NoPrefix |
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | align |
            (align.HasFlag(TextFormatFlags.WordBreak) ? 0 : TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine));
    }

    internal static void Icon(Graphics g, string icon, Color ink, int x, int y, int size)
    {
        var svg = SvgBitmap.Create(CrimsonIcons.Image(icon, ink));
        using var bitmap = svg.Render(new Size(size, size), null);
        g.DrawImageUnscaled(bitmap, x, y);
    }

    internal static void Photo(Graphics g, Image? photo, Rectangle box, int radius)
    {
        var state = g.Save();
        using var path = new GraphicsPath();
        path.AddRoundedRectangle(box, new Size(radius, radius));
        g.SetClip(path, CombineMode.Intersect);
        if (photo == null)
        {
            g.FillRectangle(Brushes.AntiqueWhite, box);
            int size = Math.Min(box.Width, box.Height) / 2;
            Icon(g, "brand", CrimsonTheme.Maroon, box.X + (box.Width - size)/2, box.Y + (box.Height - size)/2, size);
        }
        else
        {
            var scale = Math.Min((float)box.Width / photo.Width, (float)box.Height / photo.Height);
            int w = (int)(photo.Width * scale), h = (int)(photo.Height * scale);
            using var matte = new SolidBrush(photo is Bitmap b ? b.GetPixel(0, 0) : CrimsonTheme.Cream);
            g.FillRectangle(matte, box);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(photo, box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
        }
        g.Restore(state);
    }
}

// Keep the native DevExpress button's keyboard, accessibility and focus handling.
internal sealed class HomeAction : SimpleButton
{
    private readonly string _icon;
    private readonly bool _primary, _iconOnly;
    private bool _hot;
    private readonly Action<Graphics, Rectangle, bool>? _paint;

    internal HomeAction(string text, string icon = "", bool primary = false, bool iconOnly = false,
        Action<Graphics, Rectangle, bool>? paint = null)
    {
        Text = AccessibleName = text;
        _icon = icon;
        _primary = primary;
        _iconOnly = iconOnly;
        _paint = paint;
        AutoSize = false;
        Margin = Padding.Empty;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hot = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hot = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 5 || Height < 5) return;
        var g = e.Graphics;
        var p = CrimsonTheme.Palette;
        var hot = Enabled && (_hot || Focused);
        g.Clear(Parent?.BackColor ?? p.Canvas);
        if (_paint != null) _paint(g, ClientRectangle, hot);
        else
        {
            var fill = _primary ? (hot ? CrimsonTheme.Maroon : CrimsonTheme.Crimson) : hot ? p.Selected : p.Card;
            if (!_iconOnly || hot)
                HomePaint.Box(g, ClientRectangle, fill, _primary ? fill : p.Border, CrimsonTheme.Pixels(this, 9));
            var ink = _primary ? CrimsonTheme.Ivory : p.Text;
            var size = CrimsonTheme.Pixels(this, 19);
            int x = _iconOnly ? (Width-size)/2 : Math.Max(5,
                (Width - TextRenderer.MeasureText(g, Text, CrimsonTheme.Strong).Width - size - 6) / 2);
            HomePaint.Icon(g, _icon, ink, x, (Height-size)/2, size);
            if (!_iconOnly) HomePaint.Text(g, Text, CrimsonTheme.Strong, ink, new(x+size+8, 0, Width-x-size-10, Height));
        }
        if (Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4),
            _primary ? Color.White : p.Text, BackColor);
    }
}

internal sealed class HomeSection : Panel
{
    private readonly string _subtitle;
    internal readonly Panel Body = new() { Margin = Padding.Empty };
    internal HomeSection(string title, string subtitle = "")
    {
        DoubleBuffered = ResizeRedraw = true;
        AccessibleName = Text = title;
        _subtitle = subtitle;
        Dock = DockStyle.Fill;
        Margin = new Padding(6);
        CrimsonTheme.WithSurface(this, Surface.Card);
        Controls.Add(Body);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Body == null) return;
        int side = CrimsonTheme.Pixels(this, 15);
        int top = CrimsonTheme.Pixels(this, _subtitle == "" ? 40 : 57);
        Body.SetBounds(side, top, Math.Max(1, Width - 2*side), Math.Max(1, Height-top-10));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = CrimsonTheme.Palette;
        var g = e.Graphics;
        g.Clear(p.Canvas);
        int d = CrimsonTheme.Pixels(this, 15);
        HomePaint.Box(g, ClientRectangle, p.Card, p.Border, d-3);
        HomePaint.Text(g, Text, HomePaint.Heading, p.Text, new(d, d/2, Width-2*d, 2*d));
        if (_subtitle != "") HomePaint.Text(g, _subtitle, CrimsonTheme.Caption, p.Muted,
            new(d, d*2+3, Width-2*d, d+5));
    }
}

internal sealed class HomeNavigation : SimpleButton
{
    private readonly string _icon;
    private readonly System.Windows.Forms.Timer _animation = new() { Interval = 16 };
    private bool _hover, _selected;
    private long _start;
    private static readonly Font Menu = new("Segoe UI", 10.8f);
    private static readonly Font LargeMenu = new("Segoe UI", 12f);

    internal HomeNavigation(string text, string icon)
    {
        Text = AccessibleName = text;
        _icon = icon;
        Cursor = Cursors.Hand;
        _animation.Tick += (_, _) =>
        {
            if (Environment.TickCount64 - _start >= 145) _animation.Stop();
            Invalidate();
        };
    }

    internal void SetActive(bool selected)
    {
        _selected = selected;
        _animation.Stop();
        if (selected && SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast)
        {
            _start = Environment.TickCount64;
            _animation.Start();
        }
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
    protected override void Dispose(bool disposing) { if (disposing) _animation?.Dispose(); base.Dispose(disposing); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var back = CrimsonTheme.Palette.Sidebar;
        g.Clear(back);
        var size = CrimsonTheme.Pixels(this, 21);
        int x = Text.Length == 0 ? (Width - size) / 2 : CrimsonTheme.Pixels(this, 13);
        if (_selected || _hover)
        {
            var fill = _selected ? CrimsonTheme.Crimson : CrimsonTheme.SidebarHover;
            if (_animation.Enabled) fill = Color.FromArgb((int)Math.Clamp(90 + (Environment.TickCount64 - _start)*165/145, 90, 255), fill);
            HomePaint.Box(g, ClientRectangle, fill, fill, CrimsonTheme.Pixels(this, 14));
        }
        HomePaint.Icon(g, _icon, CrimsonTheme.Ivory, x, (Height-size)/2, size);
        x += size + CrimsonTheme.Pixels(this, 12);
        if (Text.Length > 0)
        {
            var font = DesktopAppearance.Current.Preferences.LargeText ? LargeMenu : Menu;
            if (TextRenderer.MeasureText(g,Text,font).Width > Width-x) font = CrimsonTheme.Body;
            HomePaint.Text(g, Text, font, CrimsonTheme.Ivory, new Rectangle(x,0,Width-x,Height));
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle,-4,-4),Color.White,back);
    }
}
