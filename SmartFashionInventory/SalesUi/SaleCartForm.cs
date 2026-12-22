using System.IO;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.InventoryUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.SalesUi;

internal sealed class SaleCartForm : CrimsonForm
{
    private readonly List<CartItem> _cart = [];
    private readonly TextEdit _barcode;
    private readonly SimpleButton _find;
    internal SaveSaleRequest? Result { get; private set; }

    internal SaleCartForm(StaffApiClient client, WorkLocation[] sites, SaleRequestDetail? detail, SizeGuideSelection? recommendation = null, bool showCollection=false)
    {
        Text = detail is null ? "Yeni Satış Talebi" : "Sepeti Düzenle";
        ClientSize = new Size(showCollection?Math.Min(1520,(Screen.PrimaryScreen?.WorkingArea.Width??1366)-42):1040, 655);
        MinimumSize = new Size(760, 492);
        StartPosition = FormStartPosition.CenterParent;
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(CrimsonTheme.Gutter) };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 39));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 61));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(split);
        var searchPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, CrimsonTheme.Gap, 0) };
        CrimsonTheme.WithCard(searchPanel);
        split.Controls.Add(searchPanel, 0, 0);
        var layout = StaffUi.Layout(searchPanel);
        StaffUi.Heading(layout, "Ürün Ara");
        var location = StaffUi.Choice(layout, "Satış Konumu");
        StaffUi.Fill(location, sites.Select(x => x.Name));
        var requestedSite = detail?.Request.LocationId ?? recommendation?.LocationId;
        if (sites.Length > 0) location.SelectedIndex = Math.Max(0, Array.FindIndex(sites, x => x.Id == requestedSite));
        location.Enabled = detail is null;
        var search = _barcode = StaffUi.Field(layout, "Barkod, SKU veya Ürün Adı", max: 80);
        var product = StaffUi.Choice(layout, "Ürün / Beden / Renk");
        var visible = new LabelControl { AccessibleName = "Ürün fiyatı ve stok", AutoSizeMode = LabelAutoSizeMode.Vertical };
        layout.Add(visible);
        var image = new PictureBox { Height = 100, SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "Ürün Görseli" };
        layout.Add(image);
        image.Visible = false;
        layout.Add(new LabelControl { Text = "Miktar" });
        var amount = NewStockRequestForm.Quantity(1, 10000, 1);
        amount.AccessibleName = "Sepet Miktarı";
        layout.Add(amount);
        var lookupActions = StaffUi.Actions(layout);
        var cart = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
            Padding = new Padding(CrimsonTheme.Gap), Margin = Padding.Empty };
        cart.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        cart.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cart.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        cart.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cart.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        CrimsonTheme.WithCard(cart);
        split.Controls.Add(cart, 1, 0);
        cart.Controls.Add(Studio.Badge("sale","SATIŞ SEPETİ"), 0, 0);
        var grid = new GridControl { Dock = DockStyle.Fill, AccessibleName = "Sepet" };
        var view = new GridView();
        StockRequestsForm.ConfigureGrid(grid, view, ("Sku", "SKU"), ("Name", "Ürün"), ("Size", "Beden"), ("Color", "Renk"),
            ("Quantity", "Adet"), ("UnitPrice", "Birim Fiyat ₺"), ("Total", "Toplam ₺"));
        view.OptionsView.ColumnAutoWidth = true;
        view.Columns["Sku"].Visible=view.Columns["Size"].Visible=view.Columns["Color"].Visible=false;
        view.Columns["Name"].Width=218;
        view.Columns["Quantity"].Width=53;
        view.Columns["UnitPrice"].Width=92;
        view.Columns["Total"].Width=98;
        view.Columns["UnitPrice"].MinWidth=78;
        view.Columns["Total"].MinWidth=84;
        view.Columns["Quantity"].MinWidth=51;
        view.Columns["UnitPrice"].Caption="Birim ₺";
        view.Columns["Name"].Caption="Ürün ve seçenekler";
        view.CustomColumnDisplayText+=(_,e)=>{
            if(e.Column.FieldName=="Name" && e.ListSourceRowIndex>=0 &&
                view.GetRow(view.GetRowHandle(e.ListSourceRowIndex)) is CartItem line)
                e.DisplayText=$"{line.Name}\n{line.Sku}  ·  {line.Size}  ·  {line.Color}";
            if(e.Column.FieldName is "UnitPrice" or "Total" && e.Value is decimal value)e.DisplayText=value.ToString("N2");
        };
        var multiline=new DevExpress.XtraEditors.Repository.RepositoryItemMemoEdit {ReadOnly=true};
        grid.RepositoryItems.Add(multiline);
        view.Columns["Name"].ColumnEdit=multiline;
        view.OptionsView.RowAutoHeight=true;
        cart.Controls.Add(grid, 0, 1);
        var estimate = CrimsonTheme.Label("", CrimsonTheme.Metric);
        estimate.AccessibleName = "Tahmini Toplam";
        estimate.Dock = DockStyle.Fill;
        cart.Controls.Add(estimate, 0, 2);
        var status = CrimsonTheme.Label("", muted: true);
        status.AccessibleName = "Arama Durumu";
        layout.Add(status);
        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoSize = true };
        cart.Controls.Add(controls, 0, 3);
        var find = _find = StaffUi.Button("Ürün Ara");
        var add = StaffUi.Button("Sepete Ekle / Güncelle");
        var update = StaffUi.Button("Miktarı Güncelle");
        var remove = StaffUi.Button("Ürünü Çıkar");
        var save = StaffUi.Button("Taslağı Kaydet", primary: true);
        var close = StaffUi.Button("Vazgeç");
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        lookupActions.Controls.AddRange([find, add]);
        controls.Controls.AddRange([update, remove, save, close]);
        CrimsonTheme.WithButton(find, icon: "catalog");
        CrimsonTheme.WithButton(add, primary: true, icon: "purchase");
        SaleProduct[] results = [];
        var searchInProgress = false;
        var choice = 0;

        if (detail is not null)
            _cart.AddRange(detail.Items.Select(x => new CartItem(x.ProductId, x.Sku, x.Name, x.Size, x.Color, x.Quantity, x.CurrentKurus)));
        RefreshCart();

        async Task SearchAsync()
        {
            if (searchInProgress || location.SelectedIndex < 0) return;
            var text = search.Text.Trim();
            if (text.Length < 2) { status.Text = "Aramak için barkod, SKU veya en az iki karakter girin."; return; }
            searchInProgress = true;
            controls.Enabled = lookupActions.Enabled = false;
            location.Enabled = false;
            status.Text = "Ürünler yükleniyor…";
            try
            {
                var selected = sites[location.SelectedIndex].Id;
                var found = await client.GetAsync<SaleProduct[]>($"{SalesWorkspace.Orders}/products?locationId={selected}&q={Uri.EscapeDataString(text)}");
                if (IsDisposed) return;
                results = found;
                StaffUi.Fill(product, results.Select(x => $"{x.Sku} · {x.Name} · {x.Size} / {x.Color}"));
                if (results.Length > 0)
                {
                    var exact = Array.FindIndex(results, x => string.Equals(x.Barcode, text, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(x.Sku, text, StringComparison.OrdinalIgnoreCase));
                    product.SelectedIndex = Math.Max(0, exact);
                }
                status.Text = results.Length == 0 ? "Ürün bulunamadı." : $"{results.Length} ürün";
            }
            catch (Exception ex)
            {
                if (!IsDisposed) { status.Text = "Arama tamamlanamadı."; StaffUi.Error(this, ex); }
            }
            finally
            {
                searchInProgress = false;
                if (!IsDisposed) { controls.Enabled = lookupActions.Enabled = true; location.Enabled = detail is null; }
            }
        }

        async Task ShowProductAsync()
        {
            var version = ++choice;
            image.Image?.Dispose();
            image.Image = null;
            image.Hide();
            if (product.SelectedIndex < 0 || product.SelectedIndex >= results.Length || location.SelectedIndex < 0)
            { visible.Text = ""; return; }
            var selected = results[product.SelectedIndex];
            visible.Text = $"{selected.Name} · {selected.Size} / {selected.Color} · {selected.PriceKurus / 100m:N2} TL · Kullanılabilir: {selected.Available}";
            amount.Value = _cart.FirstOrDefault(x => x.Id == selected.Id)?.Quantity ?? 1;
            if (!selected.HasImage) return;
            try
            {
                var payload = await client.GetAsync<ProductImagePayload>($"/catalog/variants/{selected.Id}/image?locationId={sites[location.SelectedIndex].Id}");
                if (IsDisposed || version != choice) return;
                using var stream = new MemoryStream(payload.Png);
                using var bitmap = Image.FromStream(stream);
                image.Image = new Bitmap(bitmap);
                image.Show();
            }
            catch (Exception ex) when (ex is StaffApiException or ArgumentException)
            {
                if (!IsDisposed && version == choice) visible.Text += " · Görsel kullanılamıyor.";
            }
        }

        void RefreshCart()
        {
            grid.DataSource = _cart.ToArray();
            estimate.Text = $"Tahmini Toplam: {_cart.Sum(x => x.Total):N2} ₺";
        }

        void AddItem()
        {
            if (product.SelectedIndex < 0 || product.SelectedIndex >= results.Length)
            { status.Text = "Ürün seçin."; return; }
            var selected = results[product.SelectedIndex];
            var index = _cart.FindIndex(x => x.Id == selected.Id);
            if (index < 0 && _cart.Count == 50)
            { status.Text = "Sepette en fazla 50 ürün olabilir."; return; }
            var item = new CartItem(selected.Id, selected.Sku, selected.Name, selected.Size, selected.Color, (int)amount.Value, selected.PriceKurus);
            if (index < 0) _cart.Add(item); else _cart[index] = item;
            RefreshCart();
        }

        if(showCollection)
        {
            int revision=0;
            async void Pick(CatalogProduct row)
            {
                if(searchInProgress || !lookupActions.Enabled)return;
                results=[];
                StaffUi.Fill(product,[]);
                search.Text=row.Sku;
                await SearchAsync();
                if(IsDisposed)return;
                int match=Array.FindIndex(results,x=>x.Id==row.Id);
                if(match>=0) product.SelectedIndex=match;
                else DesktopLayout.Status(status,"Seçilen ürün bu konumda bulunamadı.",Tone.Warning);
            }
            var cards=new ProductCards(client,Pick,Pick){Dock=DockStyle.Fill};
            split.ColumnCount=3;
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,39));
            split.SetColumn(cart,2);
            split.Controls.Add(cards,1,0);
            void Arrange()
            {
                bool wide=split.Width>=CrimsonTheme.Pixels(this,1160);
                cards.Visible=wide;
                split.ColumnStyles[0].Width=wide?26:39;
                split.ColumnStyles[1].Width=wide?35:0;
                split.ColumnStyles[2].Width=wide?39:61;
            }
            async Task LoadModels()
            {
                int stamp=++revision;
                cards.Bind([],null);
                if(location.SelectedIndex<0)return;
                int site=sites[location.SelectedIndex].Id;
                try
                {
                    var page=await client.GetAsync<PageResult<CatalogProduct>>(
                        $"/catalog/variants?active=true&byStyle=true&sort=collection&pageSize=6&locationId={site}");
                    if(!IsDisposed && stamp==revision)cards.Bind(page.Items,site);
                }
                catch(Exception ex) when(ex is StaffApiException or System.Net.Http.HttpRequestException or OperationCanceledException)
                {
                    if(!IsDisposed && stamp==revision)cards.Hide();
                }
            }
            split.Resize+=(_,_)=>Arrange();
            Shown+=async(_,_)=>{Arrange();await LoadModels();};
            location.SelectedIndexChanged+=async(_,_)=>{Arrange();await LoadModels();};
        }
        find.Click += async (_, _) => await SearchAsync();
        search.PreviewKeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) e.IsInputKey = true;
        };
        search.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            _find.PerformClick();
        };
        product.SelectedIndexChanged += async (_, _) => await ShowProductAsync();
        location.SelectedIndexChanged += (_, _) =>
        {
            results = [];
            StaffUi.Fill(product, []);
            _cart.Clear();
            RefreshCart();
        };
        view.FocusedRowChanged += (_, _) =>
        {
            if (view.GetFocusedRow() is CartItem selected) amount.Value = selected.Quantity;
        };
        add.Click += (_, _) => AddItem();
        update.Click += (_, _) =>
        {
            if (view.GetFocusedRow() is not CartItem item) return;
            _cart[_cart.IndexOf(item)] = item with { Quantity = (int)amount.Value };
            RefreshCart();
        };
        remove.Click += (_, _) => { if (view.GetFocusedRow() is CartItem item) _cart.Remove(item); RefreshCart(); };
        save.Click += (_, _) =>
        {
            if (location.SelectedIndex < 0 || _cart.Count == 0) { status.Text = "Konum ve en az bir ürün seçin."; return; }
            Result = new SaveSaleRequest(detail?.Version, sites[location.SelectedIndex].Id,
                _cart.Select(x => new SaleQuantity(x.Id, x.Quantity)).ToArray());
            DialogResult = DialogResult.OK;
        };
        Disposed += (_, _) => image.Image?.Dispose();
        Shown += async (_, _) =>
        {
            search.Focus();
            if (detail is not null || recommendation is not { } pick || location.SelectedIndex < 0) return;
            if (sites[location.SelectedIndex].Id != pick.LocationId)
            {
                DesktopLayout.Status(status, "Önerinin satış konumu artık yetkinizde değil.", Tone.Warning);
                return;
            }

            // Search through the existing sale endpoint so the cart uses the current price and authorized stock.
            search.Text = pick.Product.Sku;
            await SearchAsync();
            if (IsDisposed) return;
            var match = Array.FindIndex(results, x => x.Id == pick.Product.ProductId &&
                x.Sku == pick.Product.Sku && x.Size == pick.Product.Size && x.Color == pick.Product.Color && x.Available > 0);
            if (match < 0)
            {
                DesktopLayout.Status(status, "Önerilen ürünün güncel stoku doğrulanamadı.", Tone.Warning);
                return;
            }
            product.SelectedIndex = match;
            if (pick.Quantity < 1 || pick.Quantity > Math.Min(10000, results[match].Available))
            {
                DesktopLayout.Status(status, "Seçilen miktar için yeterli stok yok. Miktarı kontrol edin.", Tone.Warning);
                return;
            }
            amount.Value = pick.Quantity;
            AddItem();
            DesktopLayout.Status(status, results[match].PriceKurus != pick.Product.PriceKurus
                ? "Ürün güncel fiyatla sepete eklendi." : "Ürün sepete eklendi. Satış henüz oluşturulmadı.", Tone.Success);
        };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Enter && _barcode.ContainsFocus)
        {
            _find.PerformClick();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private sealed record CartItem(int Id, string Sku, string Name, string Size, string Color, int Quantity, long PriceKurus)
    {
        public decimal UnitPrice => PriceKurus / 100m;
        public decimal Total => Quantity * PriceKurus / 100m;
    }
}
