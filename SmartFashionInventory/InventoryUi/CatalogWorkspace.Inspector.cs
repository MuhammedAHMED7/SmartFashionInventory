using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.SalesUi;
using SmartFashionInventory.TransferUi;

namespace SmartFashionInventory.InventoryUi;

internal sealed partial class CatalogWorkspace
{
    private async Task InspectAsync(CatalogProduct selected, int? site, CatalogProduct[]? family = null)
    {
        var panel = _products!.Preview!;
        _inspected = selected;
        ClearPanel(panel);
        panel.Show();
        var loading = CrimsonTheme.Label("Ürün yükleniyor…");
        panel.Controls.Add(loading);
        bool Stale() => IsDisposed || loading.IsDisposed || !GalleryActive;
        Bitmap? photo = null;
        try
        {
            var scope = site is int id ? $"locationId={id}" : "";
            family ??= await AllPagesAsync<CatalogProduct>("/catalog/variants?styleCode=" +
                Uri.EscapeDataString(selected.StyleCode) + "&" + scope);
            if (Stale()) return;
            var item = family.FirstOrDefault(p => p.Id == selected.Id);
            if (item == null) { loading.Text = "Ürün değişti. Listeyi yenileyin."; return; }
            _inspected = item;
            var balances = Has(InventoryPermissions.InventoryRead)
                ? await AllPagesAsync<StockRow>($"/inventory/balances?productId={item.Id}&{scope}") : [];
            if (Stale()) return;
            var sites = _cart != null && item.Active
                ? await Client.GetAsync<WorkLocation[]>(SalesWorkspace.Orders + "/locations") : [];
            if (Stale()) return;
            try { photo = await ReadImageAsync($"/catalog/variants/{item.Id}", "?" + scope, item.HasImage); }
            catch (Exception ex) when (ex is ArgumentException or Services.StaffApiException) { /* Optional image. */ }
            if (Stale()) return;
            var card = BuildInspector(item, family, balances, sites, site, photo);
            photo = null;
            loading.Dispose();
            panel.Controls.Add(card);
        }
        catch (Exception error) { if (!loading.IsDisposed) loading.Text = StaffUi.ErrorMessage(error); }
        finally { photo?.Dispose(); }
    }

    private Control BuildInspector(CatalogProduct item, CatalogProduct[] family, StockRow[] balances,
        WorkLocation[] sites, int? site, Bitmap? photo)
    {
        var panel = _products!.Preview!;
        var card = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = Padding.Empty,
            AccessibleName = "Ürün Detayı", Padding = new Padding(D(5),0,D(5),0) };
        card.ColumnStyles.Add(new(SizeType.Percent,100));
        void Row(Control control, int height = 0)
        {
            var index = card.RowCount++;
            control.Dock = DockStyle.Fill;
            control.Margin = Padding.Empty;
            card.RowStyles.Add(height > 0 ? new RowStyle(SizeType.Absolute,D(height)) :
                height == 0 ? new RowStyle(SizeType.AutoSize) : new RowStyle(SizeType.Percent,100));
            card.Controls.Add(control,0,index);
        }
        LabelControl Line(string text, Font font, bool muted = false)
        {
            var label = CrimsonTheme.Label(text,font,muted);
            label.AutoSizeMode = LabelAutoSizeMode.None;
            label.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
            label.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            label.ToolTip = text;
            return label;
        }
        var title = new Panel();
        var expand = new SimpleButton { Text = "↗", AccessibleName = "Ayrıntıları aç", Dock = DockStyle.Right,
            Width = D(38), ToolTip = "Tüm ürün bilgileri" };
        expand.Click += async (_, _) => await RunAsync(() => ProductDetailsAsync(item));
        var close = new SimpleButton { Text = "×", AccessibleName = "Önizlemeyi kapat", Dock = DockStyle.Right, Width = D(36) };
        close.Click += (_, _) => ClearGallery();
        var heading = Line("Ürün Detayı",HomePaint.Heading);
        heading.Dock = DockStyle.Fill;
        title.Controls.AddRange([heading,expand,close]);
        Row(title,33);
        var image = new CatalogPhoto { AccessibleName = item.Name + " · " + item.Color, Image = photo, TabStop = false,
            MinimumSize = new Size(0,D(94)), Cursor = Cursors.Hand };
        image.DoubleClick += (_,_) => expand.PerformClick();
        Row(image,-1);
        image.Margin = new Padding(0,D(7),0,D(3));
        var info = new Panel();
        var name = Line(item.Name,HomePaint.Heading);
        name.Dock = DockStyle.Fill;
        var price = new Panel { Dock = DockStyle.Right };
        string value = (item.SalePriceKurus/100m).ToString(item.SalePriceKurus%100 == 0 ? "N0" : "N2",Turkish) + " ₺";
        price.AccessibleName = value;
        price.Width = TextRenderer.MeasureText(value,CrimsonTheme.Section).Width + D(6);
        price.Paint += (_,e) => HomePaint.Text(e.Graphics,value,CrimsonTheme.Section,
            CrimsonTheme.IsDark ? CrimsonTheme.Champagne : CrimsonTheme.Crimson,price.ClientRectangle,TextFormatFlags.Right);
        info.Controls.AddRange([name,price]);
        Row(info,34);
        Row(Line("SKU: " + item.Sku,CrimsonTheme.Caption,true),21);

        void Choose(CatalogProduct next)
        {
            if (next.Id == item.Id) return;
            _ = InspectAsync(next,site,family);
        }
        var colors = new FlowLayoutPanel { AutoSize = true };
        Row(Line("Renk · " + item.Color,CrimsonTheme.Strong),24);
        foreach (var group in family.GroupBy(x => x.Color))
        {
            var next = group.OrderByDescending(p => p.Size == item.Size)
                .ThenByDescending(p => p.Active && p.AvailableAtLocation is > 0).ThenByDescending(p => p.Active).First();
            bool current = group.Key == item.Color;
            var tint = Swatch(group.Key);
            var color = new HomeAction("Renk " + group.Key, paint:(g,rect,hot) =>
            {
                var p = CrimsonTheme.Palette;
                var circle = Rectangle.Inflate(rect,-D(3),-D(3));
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var edge = new Pen(current ? CrimsonTheme.Crimson : hot ? p.Focus : p.Outline,current ? D(3) : 1);
                g.DrawEllipse(edge,circle);
                circle.Inflate(-D(3),-D(3));
                using var fill = new SolidBrush(tint ?? p.Raised);
                g.FillEllipse(fill,circle);
                if (tint == null) HomePaint.Text(g,group.Key[..Math.Min(1,group.Key.Length)],CrimsonTheme.Strong,p.Text,circle,TextFormatFlags.HorizontalCenter);
            }) { Size = new Size(D(37),D(37)), Margin = new Padding(0,0,D(7),0), ToolTip = group.Key };
            color.Click += (_,_) => Choose(next);
            colors.Controls.Add(color);
        }
        Row(colors);
        Row(Line("Beden",CrimsonTheme.Strong),24);
        var sizes = new FlowLayoutPanel { AutoSize = true };
        foreach (var group in family.GroupBy(x=>x.Size).OrderBy(x=>SizeRank(x.Key)).ThenBy(x=>x.Key))
        {
            var next = group.Where(x=>x.Color==item.Color).OrderByDescending(x=>x.Id==item.Id)
                .ThenByDescending(x=>x.Active && x.AvailableAtLocation>0).FirstOrDefault();
            bool disabled = next == null || !next.Active || next.AvailableAtLocation is <= 0;
            bool current = next?.Id == item.Id;
            var size = new HomeAction("Beden " + group.Key, paint:(g,rect,hot) =>
            {
                var p = CrimsonTheme.Palette;
                var fill = current && !disabled ? CrimsonTheme.Crimson : hot ? p.Selected : p.Card;
                var ink = disabled ? p.Muted : current ? CrimsonTheme.Ivory : p.Text;
                HomePaint.Box(g,rect,fill,current ? CrimsonTheme.Crimson : p.Outline,D(6));
                HomePaint.Text(g,group.Key,CrimsonTheme.Strong,ink,rect,TextFormatFlags.HorizontalCenter);
                if (disabled)
                {
                    using var strike = new Pen(ink,1.5f);
                    g.DrawLine(strike,5,rect.Height-6,rect.Width-5,6);
                }
            }) { Enabled = !disabled, ToolTip = disabled ? "Bu renk ve beden mevcut değil" : group.Key,
                Size = new Size(Math.Max(D(46),TextRenderer.MeasureText(group.Key,CrimsonTheme.Strong).Width+D(14)),D(34)),
                Margin = new Padding(0,0,D(6),D(4)) };
            size.Click += (_,_) => { if (next != null && !disabled) Choose(next); };
            sizes.Controls.Add(size);
        }
        Row(sizes);
        var available = balances.OrderByDescending(b=>b.Available>0 && sites.Any(s=>s.Id==b.LocationId))
            .ThenByDescending(b=>b.Available).ToArray();
        var location = Filter("Ürün stok konumu");
        StaffUi.Fill(location,available.Select(b=>b.Location));
        if (available.Length > 0) location.SelectedIndex = 0;
        var stock = Line("",CrimsonTheme.Strong);
        var summary = new TableLayoutPanel { ColumnCount=2, RowCount=1 };
        summary.ColumnStyles.Add(new(SizeType.Percent,51));
        summary.ColumnStyles.Add(new(SizeType.Percent,49));
        stock.Dock = DockStyle.Fill;
        location.Anchor = AnchorStyles.Left|AnchorStyles.Right;
        location.Visible = available.Length > 0;
        location.Enabled = available.Length > 1;
        summary.Controls.Add(stock,0,0);
        summary.Controls.Add(location,1,0);
        Row(summary,43);
        var qty = NewStockRequestForm.Quantity(1,10000,1);
        qty.AccessibleName = "Ürün adedi";
        qty.Properties.AutoHeight = location.Properties.AutoHeight = false;
        qty.Height = D(38);
        location.Height = D(32);
        qty.Properties.Appearance.Font = CrimsonTheme.Strong;
        location.Properties.Appearance.Font = CrimsonTheme.Body;
        var cart = new HomeAction("Sepete Ekle","purchase",true) { Dock=DockStyle.Fill, Margin=new Padding(D(10),0,0,0) };
        var buy = new TableLayoutPanel { ColumnCount=2, RowCount=1 };
        buy.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        buy.ColumnStyles.Add(new(SizeType.Absolute,D(116)));
        buy.ColumnStyles.Add(new(SizeType.Percent,100));
        var counter = new Panel { Dock=DockStyle.Fill, Margin=new Padding(0,D(2),0,D(2)) };
        SimpleButton Step(string label,string caption,int delta)
        {
            var button = new SimpleButton { Text=label, AccessibleName=caption, Width=D(32),
                Dock=delta<0 ? DockStyle.Left : DockStyle.Right };
            button.Click += (_,_) => qty.Value = Math.Clamp(qty.Value+delta,1,qty.Properties.MaxValue);
            return button;
        }
        qty.Dock = DockStyle.Fill;
        qty.Properties.Buttons.Clear();
        qty.Properties.Appearance.TextOptions.HAlignment=DevExpress.Utils.HorzAlignment.Center;
        counter.Controls.AddRange([qty,Step("−","Adedi azalt",-1),Step("+","Adedi artır",1)]);
        buy.Controls.Add(counter,0,0);
        buy.Controls.Add(cart,1,0);
        Row(buy,44);
        buy.Visible = _cart != null;
        StockRow? AtSite() => location.SelectedIndex >= 0 ? available[location.SelectedIndex] : null;
        void UpdateStock()
        {
            var b = AtSite();
            var count = b?.Available ?? 0;
            var text = !item.Active ? "Pasif" : b == null ? "Stok bilgisi yok" : count <= 0 ? "Tükendi" :
                b.LowStock ? $"Kritik · {count} adet" : $"{count} adet mevcut";
            DesktopLayout.Status(stock,text,b == null ? Tone.Neutral : count <= 0 ? Tone.Danger : b.LowStock ? Tone.Warning : Tone.Success);
            stock.ToolTip = text;
            qty.Properties.MaxValue = Math.Clamp(count,1,10000);
            qty.Value = 1;
            counter.Enabled = cart.Enabled = item.Active && count > 0 && sites.Any(s=>s.Id==b?.LocationId);
        }
        location.SelectedIndexChanged += (_,_) => UpdateStock();
        UpdateStock();
        cart.Click += async (_,_) =>
        {
            if (_cart == null || AtSite() is not { } b || !cart.Enabled || qty.Value < 1 || qty.Value > b.Available) return;
            var pick = new SizeGuideSelection(b.LocationId,new(item.Id,item.Sku,item.Name,item.Size,item.Color,
                item.SalePriceKurus,b.Available,item.HasImage),(int)qty.Value);
            await RunAsync(() => _cart(pick));
        };
        void Fit()
        {
            card.MinimumSize = new Size(0,D(_cart == null ? 318 : 362) +
                colors.GetPreferredSize(new Size(Math.Max(D(230),panel.ClientSize.Width-D(45)),0)).Height +
                sizes.GetPreferredSize(new Size(Math.Max(D(230),panel.ClientSize.Width-D(45)),0)).Height);
        }
        void ResizeCard(object? _, EventArgs e) => Fit();
        panel.Resize += ResizeCard;
        card.Disposed += (_,_) => panel.Resize -= ResizeCard;
        Fit();
        return card;
    }

    private static int SizeRank(string name) => name.ToUpperInvariant() switch
    {
        "XXS"=>0,"XS"=>1,"S"=>2,"M"=>3,"L"=>4,"XL"=>5,"XXL" or "2XL"=>6,"3XL"=>7,_=>8
    };

    private static Color? Swatch(string name) => name.ToLower(Turkish) switch
    {
        "siyah"=>Color.Black, "beyaz"=>Color.White, "bordo"=>CrimsonTheme.Maroon, "kırmızı"=>CrimsonTheme.Crimson,
        "lacivert"=>Color.MidnightBlue, "mavi"=>Color.SteelBlue, "açık mavi"=>Color.LightSkyBlue,
        "gri"=>Color.Gray, "antrasit"=>Color.DarkSlateGray, "bej"=>Color.Tan, "krem"=>CrimsonTheme.Cream,
        "haki"=>Color.DarkOliveGreen, "yeşil"=>Color.SeaGreen, "pembe"=>Color.Pink, "mor"=>Color.Purple,
        "sarı"=>Color.Gold, "kahverengi"=>Color.SaddleBrown, "turuncu"=>Color.DarkOrange, _=>null
    };
}
