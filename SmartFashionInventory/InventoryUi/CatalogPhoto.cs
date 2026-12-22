using DevExpress.XtraEditors;
using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.InventoryUi;

internal sealed class CatalogPhoto : PictureEdit
{
    private readonly System.Windows.Forms.Timer _motion = new() { Interval = 20 };
    private int _zoom;
    private bool _over;
    internal bool Chosen;

    internal CatalogPhoto()
    {
        Properties.ReadOnly = true;
        Properties.ShowMenu = false;
        Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        Properties.SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom;
        _motion.Tick += (_, _) =>
        {
            _zoom = Math.Clamp(_zoom + (_over ? 1 : -1), 0, 7);
            Invalidate();
            if (_zoom is 0 or 7) _motion.Stop();
        };
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _over = true;
        if (SystemInformation.IsMenuAnimationEnabled) _motion.Start();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _over = false;
        if (_zoom > 0) _motion.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 10 || Height < 10) return;
        int D(int v) => CrimsonTheme.Pixels(this,v);
        var photo = ClientRectangle;
        photo.Inflate(Width * _zoom / 200, Height * _zoom / 200);
        e.Graphics.Clear(CrimsonTheme.Palette.Card);
        HomePaint.Photo(e.Graphics, Image, photo, D(6));
        if (!Chosen) return;
        var area = new Rectangle(Width-D(34),D(5),D(29),D(26));
        HomePaint.Box(e.Graphics,area,CrimsonTheme.Crimson,CrimsonTheme.Crimson,D(6));
        using var pen = new Pen(Color.White, D(2));
        e.Graphics.DrawLines(pen, new Point[] { new(area.Left+D(7),D(18)), new(area.Left+D(12),D(23)), new(area.Left+D(22),D(12)) });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _motion.Dispose();
            Image?.Dispose();
            Image = null;
        }
        base.Dispose(disposing);
    }
}
