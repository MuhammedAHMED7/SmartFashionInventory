using System.Globalization;
using System.IO;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.InventoryUi;

internal sealed class ProductCards(StaffApiClient client, Action<CatalogProduct> select, Action<CatalogProduct> open) : FlowLayoutPanel
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private const int Batch = 6;
    private const int ThumbnailLimit = 36;
    private readonly Dictionary<(int Product, uint Version, int? Site), Bitmap> _thumbnails = [];
    private readonly Queue<(int Product, uint Version, int? Site)> _thumbnailOrder = [];
    private CatalogProduct[] _pageItems = [];
    private readonly Dictionary<Panel, ProductTile> _tiles = [];
    private SimpleButton? _more;
    private int? _site;
    private int _shown;
    private int? _selected;
    internal void SelectProduct(int? id)
    {
        _selected = id;
        while (_shown < _pageItems.Length && _pageItems.Skip(_shown).Any(p => p.Id == id)) AddTiles();
        foreach (var tile in _tiles.Values)
        {
            bool chosen = tile.Row.Id == id;
            tile.Frame.BackColor = chosen ? (CrimsonTheme.IsDark ? Color.FromArgb(77, 33, 42) : Color.FromArgb(255, 224, 227)) : CrimsonTheme.Palette.Card;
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
        _pageItems = rows;
        _site = site;
        _shown = 0;
        SuspendLayout();
        foreach (Control child in Controls.Cast<Control>().ToArray()) child.Dispose();
        _tiles.Clear();
        _more = null;
        if (rows.Length == 0)
            Controls.Add(CrimsonTheme.Label("Aramanıza uyan ürün bulunamadı.", muted: true));
        else
            AddTiles();
        ResumeLayout();
    }

    private void AddTiles()
    {
        _more?.Dispose();
        _more = null;
        foreach (var row in _pageItems.Skip(_shown).Take(Batch))
        {
            var tile = CreateTile(row);
            _tiles.Add(tile.Frame, tile);
            Controls.Add(tile.Frame);
            _shown++;
        }
        if (_shown < _pageItems.Length)
        {
            _more = StaffUi.Button("Bu Sayfada Devam Et");
            _more.Click += (_, _) => AddTiles();
            Controls.Add(_more);
        }
        _ = LoadVisibleAsync();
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
        var frame = new Panel { Size = new Size(CrimsonTheme.Pixels(this, 228), CrimsonTheme.Pixels(this, 320)),
            Padding = new Padding(CrimsonTheme.SectionGap - CrimsonTheme.Unit), Margin = new Padding(0, 4, 12, 10), AccessibleName = row.Name };
        CrimsonTheme.WithCard(frame);
        var fields = StaffUi.Layout(frame);
        fields.AutoScroll = false;
        fields.Padding = Padding.Empty;
        var cover = new Panel { Height = CrimsonTheme.Pixels(this, 106), AccessibleName = "Ürün fotoğrafı" };
        CrimsonTheme.WithSurface(cover, Surface.Raised);
        var image = new PictureEdit { Dock = DockStyle.Fill, AccessibleName = row.Name + " görseli", TabStop = false };
        image.Properties.SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom;
        image.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        image.Properties.ReadOnly = true;
        image.Properties.ShowMenu = false;
        var placeholder = CrimsonTheme.Label("Görsel yok", CrimsonTheme.Caption, muted: true);
        placeholder.Dock = DockStyle.Fill;
        placeholder.AutoSizeMode = LabelAutoSizeMode.None;
        placeholder.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        placeholder.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        cover.Controls.Add(image);
        cover.Controls.Add(placeholder);
        image.Hide();
        fields.Add(cover);
        var title = CrimsonTheme.Label(row.Name, CrimsonTheme.Strong);
        title.AutoSizeMode = LabelAutoSizeMode.None;
        title.Height = CrimsonTheme.Pixels(this, 24);
        title.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
        fields.Add(title);
        _description.SetToolTip(title, row.Name);
        var variant = CrimsonTheme.Label($"{row.Size} / {row.Color}  ·  {row.Sku}", CrimsonTheme.Caption, muted: true);
        variant.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
        variant.AutoSizeMode = LabelAutoSizeMode.None;
        variant.Height = CrimsonTheme.Pixels(this, 20);
        _description.SetToolTip(variant, $"{row.Brand} · {row.Sku} · {row.Size} / {row.Color}");
        fields.Add(variant);
        fields.Add(CrimsonTheme.Label($"{(row.SalePriceKurus / 100m).ToString("N2", Turkish)} ₺", CrimsonTheme.Section));
        var availability = CrimsonTheme.Label(row.Active ? "Aktif · Stok için konum seçin" : "Pasif", CrimsonTheme.Caption, muted: true);
        if (row.Active && row.AvailableAtLocation is int available)
            DesktopLayout.Status(availability, available > 0 ? $"Aktif · Kullanılabilir {available}" : "Aktif · Stok yok",
                available > 0 ? Tone.Success : Tone.Warning);
        else if (row.Active && _site.HasValue)
            availability.Text = "Aktif · Stok bilgisi yok";
        fields.Add(availability);
        var show = StaffUi.Button("Ürün Detayları");
        show.AccessibleName = row.Name + " · Ürün Detayları";
        show.Click += (_, _) => open(row);
        fields.Add(show);
        void Wire(Control control)
        {
            if (control != show)
            {
                control.Click += (_, _) => select(row);
                control.DoubleClick += (_, _) => open(row);
            }
            foreach (Control child in control.Controls) Wire(child);
        }
        Wire(frame);
        frame.Paint += (_, e) =>
        {
            if (_selected != row.Id) return;
            using var pen = new Pen(Color.FromArgb(185, 28, 53), 3);
            e.Graphics.DrawRectangle(pen, 1, 1, frame.Width - 3, frame.Height - 3);
        };
        void Mark(object? sender, PaintEventArgs e)
        {
            if (_selected != row.Id || sender is not Control canvas) return;
            var x = canvas.Width - 28;
            using var red = new SolidBrush(Color.FromArgb(185, 28, 53));
            e.Graphics.FillEllipse(red, x, 4, 24, 24);
            using var check = new Pen(Color.White, 2);
            e.Graphics.DrawLines(check, new Point[] { new(x + 5,16), new(x + 10,21), new(x + 19,11) });
        }
        image.Paint += Mark;
        placeholder.Paint += Mark;
        frame.Disposed += (_, _) => { image.Image?.Dispose(); };
        return new ProductTile(row, frame, image, placeholder);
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
                            var scale = Math.Min(1d, 200d / Math.Max(source.Width, source.Height));
                            thumb = new Bitmap(source, new Size(Math.Max(1, (int)(source.Width * scale)), Math.Max(1, (int)(source.Height * scale))));
                            if (_thumbnails.Count == ThumbnailLimit && _thumbnails.Remove(_thumbnailOrder.Dequeue(), out var evicted))
                                evicted.Dispose();
                            _thumbnails.Add(identity, thumb);
                            _thumbnailOrder.Enqueue(identity);
                        }
                        tile.Image.Image = new Bitmap(thumb);
                        tile.Image.Show();
                        tile.Placeholder.Hide();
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

    private sealed record ProductTile(CatalogProduct Row, Panel Frame, PictureEdit Image, LabelControl Placeholder)
    {
        internal bool Read { get; set; }
    }
}
