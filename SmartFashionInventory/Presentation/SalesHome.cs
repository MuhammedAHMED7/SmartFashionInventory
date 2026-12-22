using System.Globalization;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using static SmartFashionInventory.Presentation.HomePaint;

namespace SmartFashionInventory.Presentation;

internal sealed class SalesHome : Panel
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private readonly StaffApiClient _client;
    private readonly Func<int, int?, Task> _detail;
    private readonly Action _queue, _low, _assistant, _notices;
    private readonly TableLayoutPanel _layout = Grid(100);
    private readonly TableLayoutPanel _metrics = Grid(20, 20, 20, 20, 20);
    private readonly HomeSection _trend = new("Satış trendi", "Son 7 gün   ·   Adet");
    private readonly HomeSection _critical = new("Kritik stok");
    private readonly HomeSection _popular = new("Çok satanlar", "Son 30 gün");
    private readonly HomeSection _recent = new("Son işlemler");
    private readonly LabelControl _status = CrimsonTheme.Label("", CrimsonTheme.Caption, true);
    private readonly Dictionary<int, Bitmap?> _photos = [];
    private readonly ToolTip _hints = new();
    private bool _loading, _opening;
    private string _advice = "Stok bilgileri yükleniyor…";

    internal SalesHome(StaffApiClient client, StaffProfile profile, Func<Task>? sale, Func<Task>? sizeGuide,
        Action low, Action queue, Func<int, int?, Task> detail, Action assistant, Action notices)
    {
        _client = client;
        _detail = detail;
        _queue = queue;
        _low = low;
        _assistant = assistant;
        _notices = notices;
        DoubleBuffered = AutoScroll = true;
        AccessibleName = "Satış Danışmanı Paneli";
        var heading = Grid(100, 0);
        heading.ColumnStyles[1].SizeType = SizeType.AutoSize;
        heading.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var sites = string.Join(" · ", profile.Locations.Select(x => x.Name));
        var identity = new Panel { Dock = DockStyle.Fill, Margin = new Padding(6, 0, 0, 0),
            AccessibleName = profile.DisplayName + " · " + profile.Role.Name + " · " + sites };
        _hints.SetToolTip(identity, identity.AccessibleName);
        identity.Resize += (_, _) => identity.Invalidate();
        identity.Paint += (_, e) =>
        {
            var h = identity.Height;
            HomePaint.Text(e.Graphics, "Merhaba, " + profile.DisplayName.Split(' ')[0], Greeting,
                CrimsonTheme.Palette.Text, new(0, 0, identity.Width, h*3/5));
            HomePaint.Text(e.Graphics, profile.Role.Name + "   •   " + (sites.Length > 0 ? sites : "Konum atanmamış"),
                CrimsonTheme.Body, CrimsonTheme.Palette.Muted, new(0, h*3/5-2, identity.Width, h*2/5));
        };
        heading.Controls.Add(identity, 0, 0);
        var actions = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false };
        var refresh = new HomeAction("Yenile", "refresh", iconOnly:true) { Size = new Size(36, 42) };
        refresh.Click += async (_, _) => await LoadAsync();
        _hints.SetToolTip(refresh, "Göstergeleri yenile (F5)");
        actions.Controls.Add(refresh);
        void AddAction(string title, string icon, Func<Task>? handler, bool primary)
        {
            if (handler == null) return;
            var button = new HomeAction(title, icon, primary) { Size = new Size(primary ? 144 : 164, 42), Margin = new Padding(12,0,3,0) };
            button.Click += async (_, _) => await handler();
            actions.Controls.Add(button);
        }
        AddAction("Yapay Zekâ Asistanı", "sparkle", () => { _assistant(); return Task.CompletedTask; }, false);
        actions.Controls[actions.Controls.Count - 1].Width = D(196);
        AddAction("Beden Rehberi", "fit", sizeGuide, false);
        AddAction("Yeni Satış", "plus", sale, true);
        heading.Controls.Add(actions, 1, 0);

        _layout.Dock = DockStyle.None;
        _layout.Padding = new Padding(12, 3, 12, 0);
        _layout.RowCount = 5;
        _layout.RowStyles.Add(new(SizeType.Absolute, 73));
        _layout.RowStyles.Add(new(SizeType.Absolute, 95));
        _layout.RowStyles.Add(new(SizeType.Percent, 48));
        _layout.RowStyles.Add(new(SizeType.Percent, 52));
        _layout.RowStyles.Add(new(SizeType.AutoSize));
        _layout.Controls.Add(heading, 0, 0);
        _layout.Controls.Add(_metrics, 0, 1);
        var middle = Grid(58, 42);
        middle.Controls.Add(_trend, 0, 0);
        middle.Controls.Add(_critical, 1, 0);
        var all = new HomeAction("Tümünü gör", paint: (g,b,hot) =>
        {
            HomePaint.Text(g, "Tümünü gör  ↗", CrimsonTheme.Strong, hot ? CrimsonTheme.Palette.Text : Gold,
                b, TextFormatFlags.Right);
        }) { Size = new Size(130, 30) };
        all.Click += (_, _) => low();
        _critical.Controls.Add(all);
        _critical.Resize += (_, _) => all.Location = new Point(_critical.Width - all.Width - D(16), D(7));
        _layout.Controls.Add(middle, 0, 2);
        var bottom = Grid(58, 42);
        bottom.Controls.Add(_popular, 0, 0);
        var side = Grid(100);
        side.RowStyles.Add(new(SizeType.Percent, 57));
        side.RowStyles.Add(new(SizeType.Percent, 43));
        side.Controls.Add(_recent, 0, 0);
        var tip = new HomeAction("Asistan önerisi", paint: DrawAdvice) { Margin = new Padding(6), Dock = DockStyle.Fill };
        tip.Click += (_, _) => _assistant();
        side.Controls.Add(tip, 0, 1);
        bottom.Controls.Add(side, 1, 0);
        _layout.Controls.Add(bottom, 0, 3);
        _status.Margin = new Padding(6, 0, 6, 2);
        _layout.Controls.Add(_status, 0, 4);
        Controls.Add(_layout);
        Resize += (_, _) => Fit();
        DpiChangedAfterParent += (_, _) => Fit();
        Fit();
    }

    private int D(int value) => CrimsonTheme.Pixels(this, value);

    private void Fit()
    {
        var width = Math.Max(ClientSize.Width, D(922));
        var height = Math.Max(ClientSize.Height, D(626));
        _layout.RowStyles[0].Height = Math.Clamp(height / 10, D(69), D(92));
        _layout.RowStyles[1].Height = Math.Clamp(height / 8, D(92), D(126));
        _layout.Size = new Size(width, height);
        _layout.Invalidate(true);
    }

    private static TableLayoutPanel Grid(params float[] widths)
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = widths.Length,
            Margin = Padding.Empty, Padding = Padding.Empty };
        foreach (var percent in widths) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, percent));
        return grid;
    }

    private static void Clear(Control panel)
    {
        foreach (var item in panel.Controls.Cast<Control>().ToArray()) item.Dispose();
    }

    internal async Task LoadAsync()
    {
        if (_loading || IsDisposed) return;
        _loading = true;
        DesktopLayout.Status(_status, "Göstergeler yükleniyor…", Tone.Info);
        try
        {
            var data = await _client.GetAsync<OperationsDashboard>("/reports/dashboard");
            var overview = await _client.GetAsync<WorkspaceOverview>("/reports/overview");
            var low = await _client.GetAsync<PageResult<StockRow>>("/inventory/balances?low=true&active=true&sort=available&pageSize=3");
            if (IsDisposed) return;
            _layout.SuspendLayout();
            try
            {
                foreach (var section in new[] { _trend, _popular, _critical, _recent }) Clear(section.Body);
                Clear(_metrics);
                ClearPhotos();
                var stats = overview.Today.Concat(data.Metrics.Where(x =>
                    x.Label is "Kullanılabilir Stok" or "Kritik Stok" or "Kasada Bekleyen Talepler"));
                foreach (var metric in stats) AddMetric(metric);
                _trend.Body.Controls.Add(OperationsChart.Create(new("sales-daily", "Son 7 gün", false), overview.Week, area: true));
                ShowLow(low.Items);
                ShowPopular(overview.Popular);
                ShowActivity(overview.Activity);
                _layout.Invalidate(true);
            }
            finally { _layout.ResumeLayout(); }

            var photos = low.Items.Where(i => i.HasImage).Select(i => i.ProductId)
                .Concat(overview.Popular.Where(i => i.HasImage).Select(i => i.Id)).Distinct().ToArray();
            foreach (var batch in photos.Chunk(3))
            {
                if (IsDisposed) return;
                await Task.WhenAll(batch.Select(LoadPhotoAsync));
            }
            if (!IsDisposed) DesktopLayout.Status(_status, "Göstergeler güncel.", Tone.Success);
        }
        catch (Exception ex)
        {
            if (!IsDisposed) DesktopLayout.Status(_status, StaffUi.ErrorMessage(ex) + " Yenile ile tekrar deneyin.", Tone.Danger);
        }
        finally { _loading = false; }
    }

    private async Task LoadPhotoAsync(int id)
    {
        try
        {
            var bytes = await _client.GetAsync<ProductImagePayload>($"/catalog/variants/{id}/image");
            if (IsDisposed) return;
            _photos[id] = DesktopAppearance.OpenRemoteLogo(bytes.Png);
            _critical.Invalidate(true);
            _popular.Invalidate(true);
        }
        catch (Exception) { /* The SKU remains available through the hanger placeholder. */ }
    }

    private void ClearPhotos()
    {
        foreach (var photo in _photos.Values) photo?.Dispose();
        _photos.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { ClearPhotos(); _hints.Dispose(); }
        base.Dispose(disposing);
    }

    private void AddMetric(ReportMetric metric)
    {
        var (name, icon, suffix) = metric.Label switch
        {
            "Bugünkü satış adedi" => ("Bugün satılan", "brand", " adet"),
            "Bugünkü satış tutarı" => ("Bugünkü satış", "money", ""),
            "Kullanılabilir Stok" => ("Kullanılabilir stok", "stock", ""),
            "Kritik Stok" => ("Kritik stok", "warning", " SKU"),
            _ => ("Kasada bekleyen", "next", " işlem")
        };
        var value = metric.Money ? (metric.Value / 100m).ToString(metric.Value % 100 == 0 ? "N0" : "N2", Turkish) + " ₺"
            : metric.Value.ToString("N0", Turkish) + suffix;
        var tile = new HomeAction(name, paint: (g, b, hot) =>
        {
            var p = CrimsonTheme.Palette;
            var x = D(13);
            var size = D(22);
            Box(g, b, hot ? p.Raised : p.Card, hot ? Gold : p.Border, D(11));
            var textWidth = b.Width - 2*x;
            HomePaint.Text(g, name, b.Width < D(210) ? CrimsonTheme.Caption : CrimsonTheme.Body, p.Muted,
                new(x, D(7), textWidth - size, b.Height * 2/5));
            HomePaint.Icon(g, icon, Gold, b.Width - size - x, D(11), size);
            var font = Number;
            if (TextRenderer.MeasureText(g,value,font).Width > textWidth) font = Heading;
            if (TextRenderer.MeasureText(g,value,font).Width > textWidth) font = CrimsonTheme.Strong;
            HomePaint.Text(g, value, font, icon == "warning" && metric.Value > 0 ? p.WarningInk : p.Text,
                new(x, b.Height * 2/5, textWidth, b.Height/2));
        }) { AccessibleDescription = value, Dock = DockStyle.Fill, Margin = new Padding(6) };
        _hints.SetToolTip(tile, name + " · " + value);
        if (icon == "warning") tile.Click += (_, _) => _low();
        else if (icon == "next") tile.Click += (_, _) => _queue();
        else { tile.TabStop = false; tile.Cursor = Cursors.Default; tile.AccessibleRole = AccessibleRole.StaticText; }
        _metrics.Controls.Add(tile);
    }

    private async Task OpenAsync(int id, int? site)
    {
        if (_opening) return;
        _opening = true;
        try { await _detail(id, site); }
        catch (Exception ex) { if (!IsDisposed) DesktopLayout.Status(_status, StaffUi.ErrorMessage(ex), Tone.Warning); }
        finally { _opening = false; }
    }

    private static void Empty(Panel host, string explanation)
    {
        var message = CrimsonTheme.Label(explanation, CrimsonTheme.Body, true);
        message.Dock = DockStyle.Fill;
        message.AutoSizeMode = LabelAutoSizeMode.None;
        message.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        message.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        host.Controls.Add(message);
    }

    private void ShowLow(StockRow[] items)
    {
        if (items.Length == 0)
        {
            _advice = "Kritik seviyede aktif ürün yok. Satış öncesi beden ve renk uygunluğunu kontrol edin.";
            Empty(_critical.Body, "Kritik seviyede aktif ürün bulunmuyor.");
            return;
        }
        var first = items[0];
        _advice = $"{first.Product} · {first.Color} / {first.Size} · " +
            (first.Available == 0 ? "Tükendi." : $"Son {first.Available} adet.") + " Alternatifleri kontrol edin.";
        var list = Grid(100);
        _critical.Body.Controls.Add(list);
        foreach (var item in items)
        {
            list.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / items.Length));
            var title = item.Product;
            var variant = $"{item.Color} · {item.Size}  ·  {item.Location}";
            var count = item.Available == 0 ? "Tükendi" : $"{item.Available} adet";
            var row = new HomeAction(title, paint: (g,b,hot) =>
            {
                var p = CrimsonTheme.Palette;
                if (hot) g.Clear(p.Raised);
                int side = Math.Min(D(67), b.Height-D(10)), x = side + D(13);
                Photo(g, _photos.GetValueOrDefault(item.ProductId), new(2, (b.Height-side)/2, side, side), D(6));
                HomePaint.Text(g, title, CrimsonTheme.Strong, p.Text,
                    new(x,b.Height/2-D(22), b.Width-x-D(94),D(23)));
                HomePaint.Text(g, variant, CrimsonTheme.Caption, p.Muted,
                    new(x,b.Height/2, b.Width-x-D(94),D(22)));
                HomePaint.Text(g, count, CrimsonTheme.Strong, p.WarningInk,
                    new(b.Width-D(100),0,D(77),b.Height),TextFormatFlags.Right);
                HomePaint.Text(g, "›", Heading,p.Muted,new(b.Width-D(14),0,D(14),b.Height));
                if (item != items[^1]) { using var line = new Pen(p.Border); g.DrawLine(line,0,b.Bottom-1,b.Width,b.Bottom-1); }
            }) { Dock = DockStyle.Fill, AccessibleName = "Kritik ürün " + item.Sku, AccessibleDescription = variant + " · " + count };
            row.Click += async (_, _) => await OpenAsync(item.ProductId, item.LocationId);
            _hints.SetToolTip(row, title + " · " + variant + " · " + count);
            list.Controls.Add(row);
        }
    }

    private void ShowPopular(PopularItem[] products)
    {
        if (products.Length == 0)
        {
            Empty(_popular.Body, "Son 30 günde tamamlanmış satışınız yok. İlk satışınızdan sonra ürünler burada listelenir.");
            return;
        }
        var gallery = Grid(Enumerable.Repeat(100f / products.Length, products.Length).ToArray());
        _popular.Body.Controls.Add(gallery);
        foreach (var product in products)
        {
            var price = (product.PriceKurus / 100m).ToString(product.PriceKurus % 100 == 0 ? "N0" : "N2", Turkish) + " ₺";
            var tile = new HomeAction(product.Name, paint: (g,b,hot) =>
            {
                var p = CrimsonTheme.Palette;
                if (hot) g.Clear(p.Raised);
                int h = b.Height - D(69);
                Photo(g, _photos.GetValueOrDefault(product.Id), new(1, 1, b.Width-2, h-2), D(8));
                HomePaint.Text(g, product.Name, CrimsonTheme.Strong, p.Text, new(1,h+D(4),b.Width-2,D(39)), TextFormatFlags.WordBreak);
                HomePaint.Text(g, price, CrimsonTheme.Strong, Gold, new(1,h+D(44),b.Width-2,D(22)));
            })
            {
                Dock = DockStyle.Fill, Margin = new Padding(4, 0, 4, 0),
                AccessibleName = "Çok satan " + product.Sku, AccessibleDescription = product.Name + " · " + price
            };
            tile.Click += async (_, _) => await OpenAsync(product.Id, null);
            _hints.SetToolTip(tile, $"{product.Name} · {product.Sku} · {price} · {product.Units} adet satıldı");
            gallery.Controls.Add(tile);
        }
    }

    private void ShowActivity(string[] activity)
    {
        if (activity.Length == 0) { Empty(_recent.Body, "Henüz tamamlanmış bir satışınız yok."); return; }
        var rows = Grid(100);
        _recent.Body.Controls.Add(rows);
        foreach (var record in activity)
        {
            var parts = record.Split('·', 2, StringSplitOptions.TrimEntries);
            rows.RowStyles.Add(new RowStyle(SizeType.Percent, 100f/activity.Length));
            var row = new HomeAction(record, paint: (g,b,hot) =>
            {
                var p = CrimsonTheme.Palette;
                if (hot) g.Clear(p.Raised);
                HomePaint.Icon(g, record.Contains("kasaya", StringComparison.Ordinal) ? "next" : "check", Gold, D(4), (b.Height-D(20))/2, D(20));
                HomePaint.Text(g, parts[^1], CrimsonTheme.Body, p.Text, new(D(35),0,b.Width-D(132),b.Height));
                if (parts.Length > 1) HomePaint.Text(g, parts[0], CrimsonTheme.Caption, p.Muted,
                    new(b.Width-D(95),0,D(94),b.Height),TextFormatFlags.Right);
            }) { Dock = DockStyle.Fill };
            _hints.SetToolTip(row, "Bildirimleri aç");
            row.Click += (_, _) => _notices();
            rows.Controls.Add(row);
        }
    }

    private void DrawAdvice(Graphics g, Rectangle b, bool hot)
    {
        Box(g, b, hot ? CrimsonTheme.Maroon : Color.FromArgb(60,22,31), CrimsonTheme.Maroon, D(11));
        var y = Math.Max(D(6), (b.Height - D(80))/2);
        HomePaint.Icon(g, "sparkle", CrimsonTheme.Champagne, D(14), y+D(5), D(23));
        var x = D(46);
        HomePaint.Text(g, "Asistan önerisi", b.Height>D(108) ? Heading : CrimsonTheme.Strong, CrimsonTheme.Ivory, new(x,y,b.Width-x-D(10),D(28)));
        HomePaint.Text(g, _advice, b.Height>D(108) ? CrimsonTheme.Body : CrimsonTheme.Caption, CrimsonTheme.Ivory, new(x,y+D(29),b.Width-x-D(12),b.Height-y-D(32)),
            TextFormatFlags.WordBreak);
    }
}
