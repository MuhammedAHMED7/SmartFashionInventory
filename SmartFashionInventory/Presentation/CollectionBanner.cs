using System.Drawing.Drawing2D;
namespace SmartFashionInventory.Presentation;

internal sealed class CollectionBanner : Control
{
    private readonly Bitmap _image;
    private int _row;
    internal CollectionBanner()
    {
        DoubleBuffered=true;
        using var input=typeof(CollectionBanner).Assembly.GetManifestResourceStream("StoreCollections.png")!;
        using var source=Image.FromStream(input);
        _image=new Bitmap(source);
        SetStyle(ControlStyles.ResizeRedraw,true);
        Studio.Corners(this);
    }
    private string _caption="";
    internal void Set(int row,string title,string? caption=null)
    {
        _row=row;
        _caption=caption??"F A S H I O N    /    "+(_row==1?"KADIN":_row==2?"ÇOCUK":"ERKEK");
        AccessibleName=Text=title;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(Width<2 || Height<2)return;
        var g=e.Graphics;
        int D(int x)=>CrimsonTheme.Pixels(this,x);
        int h=_image.Height/3;
        float scale=Math.Max(1f*Width/_image.Width,1f*Height/h);
        int sw=(int)(Width/scale),sh=(int)(Height/scale);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.DrawImage(_image,ClientRectangle,new Rectangle((_image.Width-sw)/2,h*_row+(h-sh)/2,sw,sh),GraphicsUnit.Pixel);
        using var wash=new LinearGradientBrush(ClientRectangle,Color.FromArgb(220,25,12,12),Color.FromArgb(10,35,16,14),0f);
        g.FillRectangle(wash,ClientRectangle);
        int y=Height/2;
        HomePaint.Text(g,_caption,Studio.Micro,
            Color.FromArgb(255,224,177),new(D(26),y-D(28),Width-D(36),D(19)));
        HomePaint.Text(g,Text,Studio.PageTitle,CrimsonTheme.Ivory,new(D(24),y-D(11),Width-D(30),D(44)));
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing)_image.Dispose();
        base.Dispose(disposing);
    }
}
