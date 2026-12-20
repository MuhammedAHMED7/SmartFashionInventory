using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DevExpress.XtraEditors;
using DevExpress.Utils;

namespace SmartFashionInventory.Presentation;

/// <summary>Reference geometry is a 594 × 780 card in a 1672 × 940 studio.</summary>
internal sealed class EntryScene : Panel
{
    private readonly CrimsonForm _form;
    private readonly string _title;
    private readonly bool _login;
    private readonly EntryAction _motion = new("", EntryIcon.Motion);
    private readonly EntryAction _theme = new("", EntryIcon.Theme);
    private readonly EntryAction _close;
    private readonly ToolTip _tips = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 40 };
    private readonly Stopwatch _clock = new();
    private readonly DesktopAppearance _brand = DesktopAppearance.Current;
    private readonly List<(Control Item, Rectangle Box)> _items = [];
    private sealed record Garment(Bitmap Image, Rectangle Box, double Period, bool Left)
    {
        internal Point Position = Box.Location;
        internal void Advance(double seconds)
        {
            double phase = seconds*Math.Tau/Period + Period;
            var travel = Math.Min(12,Box.Width/54d);
            Position = new Point(Box.X+(int)Math.Round(travel*.55*Math.Cos(phase)),
                Box.Y+(int)Math.Round(travel*Math.Sin(phase)));
        }
    }
    private readonly List<Garment> _pieces = [];
    private Rectangle _card;
    private Bitmap? _still;
    private Bitmap? _garments;
    private Bitmap? _wall;
    private bool _night;
    private bool _online, _paused, _loaded;
    private Font? _editorFont;

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool ReadSetting(uint action, uint parameter, out int value, uint flags);

    internal EntryScene(CrimsonForm form, string title, bool login = false)
    {
        _form = form;
        _title = title;
        _login = login;
        _close = login ? new("Geri",EntryIcon.Back) : new("Çıkış",EntryIcon.Power);
        DoubleBuffered = true;
        Dock = DockStyle.Fill;
        AccessibleName = title;
        form.Text = title;
        form.ClientSize = new Size(1200, 675);
        form.MinimumSize = new Size(710, 465);
        form.StartPosition = FormStartPosition.CenterParent;
        CrimsonTheme.WithSurface(this, Surface.Card);
        Controls.AddRange([_motion,_theme,_close]);
        _motion.TabIndex = 40;
        _theme.TabIndex = 41;
        _close.TabIndex = 42;
        DesktopLayout.BindThemeButton(_theme, form, _tips);
        _tips.SetToolTip(_close,_close.Text);
        if (login) _close.DialogResult = DialogResult.Cancel;
        else _close.Click += (_,_) => form.Close();
        form.CancelButton = _close;
        _motion.Click += (_,_) => { _paused = !_paused; SyncAnimation(); };
        form.Controls.Add(this);
        form.Load += Loaded;
        form.Resize += WindowChanged;
        form.EnabledChanged += WindowChanged;
        form.Activated += WindowChanged;
        _brand.BrandingChanged += BrandChanged;
        CrimsonTheme.Changed += RefreshScene;
        _timer.Tick += Frame;
        BrandChanged();
    }

    private void BrandChanged()
    {
        AccessibleDescription = _brand.StoreName + (_online ? " · Çevrimiçi" : "");
        RefreshScene();
    }

    internal void Place(Control item, int x, int y, int width, int height)
    {
        item.TabIndex = _items.Count;
        if (item is LabelControl label)
        {
            label.AutoSizeMode = LabelAutoSizeMode.None;
            label.Appearance.Options.UseTextOptions = true;
            label.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            label.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            label.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        }
        if (item is TextEdit editor) editor.Properties.AutoHeight = false;
        _items.Add((item,new Rectangle(x,y,width,height)));
        Controls.Add(item);
    }

    internal void MoveAction(Control item, int y)
    {
        var index = _items.FindIndex(x => x.Item == item);
        var box = _items[index].Box;
        box.Y = y;
        _items[index] = (item,box);
        PerformLayout();
    }

    internal void Connected(bool online)
    {
        if (_online == online) return;
        _online = online;
        BrandChanged();
    }

    private void Loaded(object? sender, EventArgs args)
    {
        _loaded = true;
        if (_form.Owner is ServerConnectionForm owner)
        {
            _form.StartPosition = FormStartPosition.Manual;
            if (owner.WindowState == FormWindowState.Maximized) _form.WindowState = FormWindowState.Maximized;
            else _form.Bounds = owner.Bounds;
            if (owner.Controls.OfType<EntryScene>().FirstOrDefault() is { } studio)
                _paused = studio._paused;
        }
        PerformLayout();
        SyncAnimation();
    }

    private void WindowChanged(object? sender, EventArgs e) => SyncAnimation();
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!_loaded) return;
        SyncAnimation();
        if (!Visible)
        {
            RefreshScene();
            ReleaseSources();
        }
    }

    private void SyncAnimation()
    {
        if (!_loaded || IsDisposed || Disposing) return;
        bool allowed = ReadSetting(0x1042,0,out var enabled,0) && enabled != 0 && !SystemInformation.HighContrast;
        _motion.Enabled = allowed;
        _motion.Paused = _paused || !allowed;
        _motion.AccessibleName = !allowed ? "Windows hareketleri kapalı" :
            _paused ? "Hareketi başlat" : "Hareketi durdur";
        _tips.SetToolTip(_motion,_motion.AccessibleName);
        _motion.Invalidate();
        var animate = !_motion.Paused && Visible && _form.Enabled && _form.WindowState != FormWindowState.Minimized;
        if (animate == _timer.Enabled) return;
        if (animate)
        {
            _clock.Start();
            _timer.Start();
        }
        else
        {
            _clock.Stop();
            _timer.Stop();
        }
    }

    private void Frame(object? sender, EventArgs e)
    {
        // Leave the card, focused edits and their caret completely outside the animation.
        var seconds = _clock.Elapsed.TotalSeconds;
        foreach (var piece in _pieces)
        {
            var previous = piece.Position;
            piece.Advance(seconds);
            if (piece.Position == previous) continue;
            var lane = piece.Left ? new Rectangle(0,0,_card.Left,Height) :
                new Rectangle(_card.Right,0,Width-_card.Right,Height);
            Invalidate(Rectangle.Intersect(lane, Rectangle.Inflate(piece.Box,16,16)));
        }
    }

    private void RefreshScene()
    {
        _still?.Dispose();
        _still = null;
        foreach (var piece in _pieces) piece.Image.Dispose();
        _pieces.Clear();
        Invalidate(true);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_form is null || Width < 100 || Height < 100) return;
        var dpi = DeviceDpi / 96f;
        int side = (int)Math.Clamp(Height*.05f,30*dpi,52*dpi);
        int top = Math.Max(6,side/3);
        int spacing = side + side/3;
        int h = Math.Min(Height - 20, (int)Math.Max(Height*.83,420*dpi));
        int w = Math.Min(Width - 24, (int)Math.Max(365*dpi,h*594f/780));
        int y = (Height-h)/2;
        if ((Width-w)/2 < 8*side)
        {
            y = Math.Max(y,side+top+6);
            h = Math.Min(h,Height-y-8);
        }
        var previous = _card;
        _card = new Rectangle((Width-w)/2,y,w,h);
        _close.SetBounds(Width-top-side,top,side,side);
        _theme.SetBounds(_close.Left-spacing,top,side,side);
        _motion.SetBounds(_theme.Left-spacing,top,side,side);
        float pixels = Math.Max(13*dpi, h*.029f);
        if (_editorFont == null || Math.Abs(_editorFont.Size-pixels) > .5f)
        {
            var old = _editorFont;
            _editorFont = new Font("Segoe UI",pixels,GraphicsUnit.Pixel);
            foreach (var (item,_) in _items)
                if (item is BaseEdit editor) editor.Properties.Appearance.Font = _editorFont;
                else if (item is LabelControl label) label.Appearance.Font = _editorFont;
            old?.Dispose();
        }
        foreach (var (item,r) in _items)
            item.SetBounds(_card.X+r.X*w/594, y+r.Y*h/780, r.Width*w/594, r.Height*h/780);
        if (previous != _card || (_still != null && _still.Size != ClientSize)) RefreshScene();
    }

    private void ReleaseSources()
    {
        _garments?.Dispose();
        _garments = null;
        _wall?.Dispose();
        _wall = null;
    }

    private static Bitmap Read(string image)
    {
        using var stream = typeof(EntryScene).Assembly.GetManifestResourceStream($"Entry{image}.png")!;
        using var source = Image.FromStream(stream);
        return new Bitmap(source);
    }

    private void Compose()
    {
        _still = new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(_still);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        if (_wall == null || _night != CrimsonTheme.IsDark)
        {
            _wall?.Dispose();
            _night = CrimsonTheme.IsDark;
            _wall = Read(_night ? "Night" : "Day");
        }
        g.DrawImage(_wall,ClientRectangle);
        var p = CrimsonTheme.Palette;
        var color = EntryAction.Accent;
        int header = _motion.Height;
        Hanger(g,new RectangleF(header*.62f,_motion.Top+header*.10f,header*1.25f,header*.8f),color);
        float limit = _card.Top < _motion.Bottom+4 ? _card.Left : _motion.Left;
        EntryAction.Caption(g,"SmartFashionInventory Pro",
            new RectangleF(header*2.08f,_motion.Top,Math.Min(header*7.9f,limit-header*2.3f),header),
            p.Text,header*.6f,"Segoe UI",FontStyle.Bold);
        PaintCard(g);
        if (_card.Left < 94) return;

        var atlas = _garments ??= Read("Garments");
        var space = _card.Left;
        var scale = Math.Min(space/539f, Height/940f);
        void Layer(int index, float anchor, float offset, float top, float size, double period)
        {
            int half = atlas.Width/2;
            int pixels = (int)Math.Round(size*scale);
            var image = new Bitmap(pixels,pixels,PixelFormat.Format32bppPArgb);
            using var canvas = Graphics.FromImage(image);
            canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var source = new Rectangle(index%2*half,index/2*half,half,half);
            canvas.DrawImage(atlas,new Rectangle(0,0,pixels,pixels),source,GraphicsUnit.Pixel);
            int y = Math.Max(_motion.Bottom+5, (int)(top*Height/940));
            var piece = new Garment(image,new Rectangle((int)(anchor+offset*scale),y,pixels,pixels),period,index is 0 or 2);
            piece.Advance(_clock.Elapsed.TotalSeconds);
            _pieces.Add(piece);
        }
        Layer(2,0,-235,541,815,14.7);
        Layer(0,space,-603,86,607,10.5);
        Layer(3,Width,-354,50,426,12.6);
        Layer(1,_card.Right,-55,198,726,11.4);
    }

    private void PaintCard(Graphics g)
    {
        var p = CrimsonTheme.Palette;
        var state = g.Save();
        g.TranslateTransform(_card.X,_card.Y);
        float w = _card.Width, h = _card.Height;
        var corner = Math.Min(w,h)*.14f;
        var rect = new RectangleF(1,1,w-2,h-2);
        var radius = new SizeF(corner,corner);
        for(int i=18;i>0;i--)
        {
            float spread = w*i/370;
            var shadow = RectangleF.Inflate(rect,spread,spread);
            shadow.Offset(-spread*.2f,spread*.68f);
            using var tint = new SolidBrush(Color.FromArgb(1+(18-i)/4,100,55,18));
            g.FillRoundedRectangle(tint,shadow,new SizeF(corner+spread*2,corner+spread*2));
        }
        using var fill = new SolidBrush(p.Card);
        g.FillRoundedRectangle(fill,rect,radius);
        using var edge = new Pen(Color.FromArgb(175,CrimsonTheme.Champagne),2.3f);
        g.DrawRoundedRectangle(edge,rect,radius);
        using var logo = _brand.OpenLogo();
        var logoHeight = h*(_login ? .066f : .092f);
        var logoRect = new RectangleF(w/2-logoHeight*.75f,h*.055f,logoHeight*1.5f,logoHeight);
        if (logo == null) Hanger(g,logoRect,EntryAction.Accent);
        else
        {
            float zoom = Math.Min(logoRect.Width/logo.Width,logoRect.Height/logo.Height);
            g.DrawImage(logo,w/2-logo.Width*zoom/2,logoRect.Y,logo.Width*zoom,logo.Height*zoom);
        }

        void Center(string text, float y, float height, float size, Color color, bool bold = false, bool serif = false) =>
            EntryAction.Caption(g,text,new RectangleF(w*.04f,h*y,w*.92f,h*height),color,h*size,
                serif ? "Georgia" : "Segoe UI",bold ? FontStyle.Bold : FontStyle.Regular);

        string name = _brand.StoreName;
        float titleY = _login ? .115f : .142f;
        float nameHeight = _login ? .086f : .116f;
        if (name.Length <= 9)
        {
            float lineY = h*(titleY+nameHeight/2);
            g.DrawLine(edge,.14f*w,lineY,.25f*w,lineY);
            g.DrawLine(edge,.75f*w,lineY,.86f*w,lineY);
        }
        Center(name,titleY,nameHeight,_login ? .058f : .085f,p.Text,serif:true);
        if (_login)
        {
            Center(_title,.208f,.08f,.052f,p.Text,true);
        }
        else
        {
            Center(_title,.29f,.105f,.077f,p.Text,true);
            Center("Çalışma alanınıza giriş yapın.",.394f,.06f,.032f,p.Text);
            if (_online)
            {
                if (_items.Any(x => x.Item.Visible && x.Item.Text == "Kaydol"))
                    g.DrawLine(edge,w*.42f,h*.799f,w*.42f,h*.839f);
                Center("Çevrimiçi",.9f,.06f,.026f,p.Text,true);
                using var dot = new SolidBrush(p.SuccessInk);
                g.FillEllipse(dot,w*.37f-h*.01f,h*.92f,h*.02f,h*.02f);
            }
        }
        g.Restore(state);
    }

    private static void Hanger(Graphics g, RectangleF box, Color color)
    {
        var saved = g.Save();
        g.TranslateTransform(box.Left,box.Top);
        g.ScaleTransform(box.Width/100,box.Height/70);
        using var pen = new Pen(color,5) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen,39,3,22,22,180,270);
        g.DrawLine(pen,50,25,50,31);
        g.DrawBezier(pen,50,31,35,41,-14,63,10,66);
        g.DrawBezier(pen,10,66,30,67,53,68,55,58);
        g.DrawBezier(pen,55,58,58,48,38,58,40,49);
        g.DrawBezier(pen,50,31,65,41,114,63,90,66);
        g.DrawLine(pen,90,66,68,66);
        g.Restore(saved);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    internal void DrawBackdrop(Graphics graphics, Rectangle bounds)
    {
        if (_still == null) graphics.Clear(CrimsonTheme.Palette.Canvas);
        else graphics.DrawImage(_still,new Rectangle(Point.Empty,bounds.Size),bounds,GraphicsUnit.Pixel);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_card.Width < 1 || Width < 100 || Height < 100) return;
        if (_still == null) Compose();
        var g = e.Graphics;
        g.DrawImageUnscaled(_still!,0,0);
        var state = g.Save();
        g.ExcludeClip(_card);
        g.ExcludeClip(new Rectangle(0,0,Width,_motion.Bottom+2));
        foreach (var piece in _pieces)
        {
            if (!e.ClipRectangle.IntersectsWith(Rectangle.Inflate(piece.Box,20,20))) continue;
            g.DrawImageUnscaled(piece.Image,piece.Position);
        }
        g.Restore(state);
        base.OnPaint(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _loaded = false;
            _timer.Dispose();
            _tips.Dispose();
            _brand.BrandingChanged -= BrandChanged;
            CrimsonTheme.Changed -= RefreshScene;
            _form.Load -= Loaded;
            _form.Resize -= WindowChanged;
            _form.EnabledChanged -= WindowChanged;
            _form.Activated -= WindowChanged;
            _editorFont?.Dispose();
            ReleaseSources();
            _still?.Dispose();
            foreach (var piece in _pieces) piece.Image.Dispose();
            _pieces.Clear();
        }
        base.Dispose(disposing);
    }
}
