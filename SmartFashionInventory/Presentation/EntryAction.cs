using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;

namespace SmartFashionInventory.Presentation;

internal enum EntryIcon { Link, Person, Shield, Continue, Power, Back, Motion, Theme }

// Keep DevExpress focus, accessibility and dialog-key handling. Only the surface is custom drawn.
internal sealed class EntryAction : SimpleButton
{
    private readonly EntryIcon _icon;
    private bool _hover;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Paused { get; set; }

    internal EntryAction(string text, EntryIcon icon = EntryIcon.Link)
    {
        Text = text;
        AccessibleName = text;
        _icon = icon;
        AutoSize = false;
        Cursor = Cursors.Hand;
        Margin = Padding.Empty;
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2 || !Circle) return;
        using var path = new GraphicsPath();
        path.AddEllipse(ClientRectangle);
        var old = Region;
        Region = new Region(path);
        old?.Dispose();
    }

    private bool Circle => _icon is EntryIcon.Theme or EntryIcon.Motion or EntryIcon.Power or EntryIcon.Back;
    internal static Color Accent => CrimsonTheme.IsDark ? CrimsonTheme.Champagne : CrimsonTheme.Crimson;

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 3 || Height < 3) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var p = CrimsonTheme.Palette;
        var primary = _icon is EntryIcon.Person or EntryIcon.Continue;
        var hot = Enabled && _hover;
        var fill = !Enabled ? p.Raised : primary ? (hot ? CrimsonTheme.Maroon : CrimsonTheme.Crimson)
            : hot ? p.Selected : p.Card;
        var ink = !Enabled ? p.Muted : primary ? Color.White : Circle ? p.Text : Accent;
        var rect = new RectangleF(1, 1, Width - 2, Height - 2);
        if (Circle && Parent is EntryScene scene) scene.DrawBackdrop(g, Bounds);
        else g.Clear(p.Card);
        using var background = new SolidBrush(fill);
        using var border = new Pen(Circle ? CrimsonTheme.Champagne : Accent, Math.Max(1.4f, Height / 42f));
        if (Circle)
        {
            g.FillEllipse(background, rect);
            g.DrawEllipse(border, rect);
            DrawIcon(g, ink, Width / 2f, Height / 2f, Height * .5f);
        }
        else
        {
            var link = _icon == EntryIcon.Link;
            using var path = new GraphicsPath();
            path.AddRoundedRectangle(rect, new SizeF(Height * .5f, Height * .5f));
            g.FillPath(background, path);
            if (!primary && !link) g.DrawPath(border, path);
            var area = ClientRectangle;
            if (!link)
            {
                var inset = Width * .12f;
                var side = Math.Min(Height * .5f, Width * .09f);
                if (_icon != EntryIcon.Continue) DrawIcon(g, ink, inset, Height / 2f, side);
                var x = Width - inset;
                var y = Height * .5f;
                using var pen = Stroke(ink, side / 16);
                g.DrawLine(pen, x - side * .45f, y, x + side * .45f, y);
                g.DrawLines(pen, new PointF[] { new(x + side*.16f,y-side*.28f), new(x+side*.45f,y), new(x+side*.16f,y+side*.28f) });
                area.Inflate(-(int)(Width*.17f),0);
            }
            Caption(g, Text, area, ink, link ? Height*.44f : Height*.39f, "Segoe UI", FontStyle.Bold);
        }
        if (Focused && ShowFocusCues)
        {
            rect.Inflate(-4,-4);
            using var focus = new Pen(ink, 1.5f) { DashStyle = DashStyle.Dot };
            if (Circle) g.DrawEllipse(focus, rect);
            else g.DrawRoundedRectangle(focus, rect, new SizeF(Height*.4f,Height*.4f));
        }
    }

    internal static void Caption(Graphics g, string text, RectangleF box, Color color, float pixels,
        string family = "Segoe UI", FontStyle style = FontStyle.Regular)
    {
        using var paint = new SolidBrush(color);
        using var format = new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter
        };
        using var font = new Font(family, Math.Max(10, pixels), style, GraphicsUnit.Pixel);
        var measure = g.MeasureString(text, font).Width;
        using var smaller = measure > box.Width ? new Font(family, Math.Max(11, pixels*box.Width/measure), style, GraphicsUnit.Pixel) : null;
        g.DrawString(text, smaller ?? font, paint, box, format);
    }

    private static Pen Stroke(Color color, float width) => new(color, Math.Max(1.5f,width))
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    private void DrawIcon(Graphics g, Color color, float x, float y, float side)
    {
        var state = g.Save();
        g.TranslateTransform(x-side/2,y-side/2);
        g.ScaleTransform(side/24,side/24);
        using var pen = Stroke(color,1.75f);
        switch (_icon)
        {
            case EntryIcon.Person:
                g.DrawEllipse(pen,7,1,10,10);
                g.DrawBezier(pen,1,23,1,11,23,11,23,23);
                break;
            case EntryIcon.Shield:
                g.DrawLines(pen, new Point[] { new(12,1),new(22,5),new(22,11) });
                g.DrawBezier(pen,22,11,22,16,18,21,12,23);
                g.DrawBezier(pen,12,23,6,21,2,16,2,11);
                g.DrawLines(pen,new Point[] { new(2,11),new(2,5),new(12,1) });
                break;
            case EntryIcon.Power:
                g.DrawArc(pen,2,3,20,20,-58,296);
                g.DrawLine(pen,12,1,12,12);
                break;
            case EntryIcon.Back:
                g.DrawLine(pen,2,12,22,12);
                g.DrawLines(pen,new Point[] { new(10,4),new(2,12),new(10,20) });
                break;
            case EntryIcon.Motion:
                if (Paused) g.DrawPolygon(pen,new Point[] { new(6,3),new(21,12),new(6,21) });
                else { pen.Width = 3; g.DrawLine(pen,8,4,8,20); g.DrawLine(pen,16,4,16,20); }
                break;
            case EntryIcon.Theme:
                if (CrimsonTheme.IsDark)
                {
                    g.DrawEllipse(pen,7,7,10,10);
                    g.TranslateTransform(12,12);
                    for (int i=0;i<8;i++) { g.DrawLine(pen,0,-9,0,-11); g.RotateTransform(45); }
                }
                else
                {
                    g.DrawBezier(pen,11,2,-5,5,3,31,21,17);
                    g.DrawBezier(pen,21,17,12,19,6,9,11,2);
                }
                break;
        }
        g.Restore(state);
    }
}
