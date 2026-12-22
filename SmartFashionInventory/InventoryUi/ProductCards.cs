using System.Globalization;
using System.IO;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using System.Drawing.Drawing2D;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.InventoryUi;

internal sealed class ProductCards(StaffApiClient client, Action<CatalogProduct> select, Action<CatalogProduct> open) : FlowLayoutPanel
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private const int ThumbnailLimit = 36;
    private readonly Dictionary<(int Product, uint Version, int? Site), Bitmap> _thumbnails = [];
    private readonly Queue<(int Product, uint Version, int? Site)> _thumbnailOrder = [];
    private readonly Dictionary<Panel, ProductTile> _tiles = [];
    private int? _site;
    private int? _selected;
    internal void SelectProduct(int? id)
    {
        _selected = id;
        foreach (var tile in _tiles.Values)
        {
            bool chosen = tile.Row.Id == id;
            tile.Image.Chosen = chosen;
            tile.Frame.Invalidate(true);
            if (chosen && Visible) ScrollControlIntoView(tile.Frame);
        }
    }
    private int _generation;
    private bool _loading;
    private bool _loadQueued;
    private readonly ToolTip _description = new();

    internal void Bind(CatalogProduct[] rows, int? site)
    {
        _generation++;
        _site = site;
        SuspendLayout();
        _description.RemoveAll();
        foreach (Control child in Controls.Cast<Control>().ToArray()) child.Dispose();
        _tiles.Clear();
        if (rows.Length == 0)
            Controls.Add(CrimsonTheme.Label("Aramanıza uyan ürün bulunamadı.", muted: true));
        foreach (var row in rows)
        {
            var tile = CreateTile(row);
            _tiles.Add(tile.Frame, tile);
            Controls.Add(tile.Frame);
        }
        FitTiles();
        ResumeLayout();
        QueueVisible();
    }

    private int D(int size) => CrimsonTheme.Pixels(this, size);

    internal bool Collection;
    private void FitTiles()
    {
        int gap = D(10);
        bool wide=Collection && Width>=D(945);
        bool scroll = wide ? Height<D(224) : Width < D(600) || Height < 2*D(205) + gap + D(9);
        if (AutoScroll != scroll) AutoScroll = scroll;
        int columns = wide ? 5 : ClientSize.Width >= D(600) ? 3 : ClientSize.Width >= D(390) ? 2 : 1;
        int w = Math.Max(D(170), (ClientSize.Width - gap * columns - 2) / columns);
        int h = Math.Max(D(205), (ClientSize.Height - gap - D(9)) / (wide?1:2));
        SuspendLayout();
        int index = 0;
        foreach (var frame in _tiles.Keys)
        {
            frame.Margin = new Padding(0, 0, gap, index++ < columns ? gap : 0);
            frame.Size = new Size(w,h);
        }
        ResumeLayout();
    }

    internal void LoadVisible() => _ = LoadVisibleAsync();

    protected override void OnScroll(ScrollEventArgs se)
    {
        base.OnScroll(se);
        QueueVisible();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (_tiles != null) FitTiles();
        QueueVisible();
    }

    private void QueueVisible()
    {
        if (_loadQueued || IsDisposed || !IsHandleCreated) return;
        _loadQueued = true;
        BeginInvoke(() =>
        {
            _loadQueued = false;
            LoadVisible();
        });
    }

    private ProductTile CreateTile(CatalogProduct row)
    {
        var frame = new TileFrame { AccessibleName = row.Name, TabStop = true, AccessibleRole = AccessibleRole.PushButton,
            Cursor = Cursors.Hand, Padding = new Padding(D(5)) };
        var image = new CatalogPhoto { Dock = DockStyle.Fill, AccessibleName = row.Name + " görseli", TabStop = false };
        var variant = CrimsonTheme.Label($"{row.Size} · {row.Color}   {row.Sku}", CrimsonTheme.Caption, muted: true);
        variant.AutoSizeMode = LabelAutoSizeMode.None;
        variant.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
        variant.Dock = DockStyle.Bottom;
        variant.Height = D(21);
        var caption = CrimsonTheme.Label(row.Name, CrimsonTheme.Strong);
        caption.Padding = variant.Padding = new Padding(D(4),0,D(3),0);
        caption.Dock = DockStyle.Bottom;
        caption.AutoSizeMode = LabelAutoSizeMode.None;
        caption.Height = D(25);
        caption.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
        var foot = new Panel { Dock = DockStyle.Bottom, Height = D(30) };
        var amount = row.AvailableAtLocation;
        var state = !row.Active ? "Pasif" : amount is null ? "Stok bilgisi yok" : amount <= 0 ? "Tükendi" :
            row.LowStock == true ? (amount <= 3 ? $"Son {amount} adet" : "Kritik stok") : "Stokta";
        var price = (row.SalePriceKurus/100m).ToString(row.SalePriceKurus % 100 == 0 ? "N0" : "N2", Turkish) + " ₺";
        frame.AccessibleDescription = $"{row.Sku} · {row.Size} · {row.Color} · {price} · {state}";
        foot.Paint += (_, e) =>
        {
            var p = CrimsonTheme.Palette;
            var ink = !row.Active || amount is null ? p.Muted : amount <= 0 ? p.DangerInk :
                row.LowStock == true ? p.WarningInk : p.SuccessInk;
            var width = TextRenderer.MeasureText(state, CrimsonTheme.Caption).Width + D(12);
            var area = Math.Max(foot.Width - width, foot.Width/2);
            var font = TextRenderer.MeasureText(price, CrimsonTheme.Section).Width > area ? CrimsonTheme.Strong : CrimsonTheme.Section;
            HomePaint.Text(e.Graphics, price, font, CrimsonTheme.IsDark ? CrimsonTheme.Champagne : p.Text, new(D(4),0,area-D(4),foot.Height));
            Studio.Chip(e.Graphics,new(area,D(3),Math.Max(2,foot.Width-area-2),foot.Height-D(6)),state,ink,CrimsonTheme.Caption);
        };
        frame.Controls.AddRange([image, caption, variant, foot]);
        CrimsonTheme.WithSurface(frame, Surface.Card);
        frame.Paint += (_, e) =>
        {
            bool chosen = _selected == row.Id;
            var p = CrimsonTheme.Palette;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(p.Canvas);
            HomePaint.Box(e.Graphics, frame.ClientRectangle,p.Card,p.Border,D(10));
            if (chosen || frame.ContainsFocus)
            {
                using var pen = new Pen(chosen ? CrimsonTheme.Crimson : p.Focus, D(3));
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(2,2,frame.Width-5,frame.Height-5),new Size(D(9),D(9)));
            }
        };
        frame.Enter += (_, _) => frame.Invalidate();
        frame.Leave += (_, _) => frame.Invalidate();
        frame.KeyDown += (_, e) =>
        {
            if (e.KeyCode is not (Keys.Space or Keys.Enter)) return;
            e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.Enter) open(row); else select(row);
        };
        foreach (var control in frame.Controls.Cast<Control>().Append(frame))
        {
            _description.SetToolTip(control, row.Name + Environment.NewLine + frame.AccessibleDescription);
            control.Click += (_, _) => select(row);
            control.DoubleClick += (_, _) => open(row);
        }
        return new ProductTile(row, frame, image);
    }

    private sealed class TileFrame : Panel
    {
        internal TileFrame()
        {
            SetStyle(ControlStyles.Selectable | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }

    private async Task LoadVisibleAsync()
    {
        if (_loading || !Visible || IsDisposed || !IsHandleCreated) return;
        _loading = true;
        var version = _generation;
        try
        {
            while (version == _generation && Visible && !IsDisposed)
            {
                var tile = _tiles.Values.FirstOrDefault(item => !item.Read && ClientRectangle.IntersectsWith(item.Frame.Bounds));
                if (tile is null) break;
                tile.Read = true;
                var row = tile.Row;
                if (row.HasImage)
                {
                    try
                    {
                        var identity = (row.Id, row.Version, _site);
                        if (!_thumbnails.TryGetValue(identity, out var thumb))
                        {
                            var scope = _site is { } site ? $"?locationId={site}" : "";
                            var image = await client.GetAsync<ProductImagePayload>($"/catalog/variants/{row.Id}/image{scope}");
                            if (version != _generation || IsDisposed || tile.Image.IsDisposed) break;
                            using var stream = new MemoryStream(image.Png);
                            using var source = Image.FromStream(stream);
                            var scale = Math.Min(1d, 350d / Math.Max(source.Width, source.Height));
                            thumb = new Bitmap(source, new Size(Math.Max(1, (int)(source.Width * scale)), Math.Max(1, (int)(source.Height * scale))));
                            if (_thumbnails.Count == ThumbnailLimit && _thumbnails.Remove(_thumbnailOrder.Dequeue(), out var evicted))
                                evicted.Dispose();
                            _thumbnails.Add(identity, thumb);
                            _thumbnailOrder.Enqueue(identity);
                        }
                        tile.Image.Image = new Bitmap(thumb);
                        tile.Image.Invalidate();
                    }
                    catch (Exception error) when (error is StaffApiException or ArgumentException) { }
                }
            }
        }
        finally
        {
            _loading = false;
            if (version != _generation) QueueVisible();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var image in _thumbnails.Values) image.Dispose();
            _thumbnails.Clear();
            _thumbnailOrder.Clear();
            _description.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed record ProductTile(CatalogProduct Row, Panel Frame, CatalogPhoto Image)
    {
        internal bool Read { get; set; }
    }
}
