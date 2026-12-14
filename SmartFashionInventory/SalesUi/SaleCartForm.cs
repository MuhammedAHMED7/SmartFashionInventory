using System.IO;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

namespace SmartFashionInventory.SalesUi;

internal sealed class SaleCartForm : XtraForm
{
    private readonly List<CartItem> _cart = [];
    internal SaveSaleRequest? Result { get; private set; }

    internal SaleCartForm(StaffApiClient client, WorkLocation[] sites, SaleRequestDetail? detail)
    {
        Text = detail is null ? "Yeni Satış Talebi" : "Sepeti Düzenle";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(770, 730);
        MinimumSize = new Size(620, 560);
        StartPosition = FormStartPosition.CenterParent;
        var layout = StaffUi.Layout(this);
        var location = StaffUi.Choice(layout, "Satış Konumu");
        StaffUi.Fill(location, sites.Select(x => x.Name));
        if (sites.Length > 0) location.SelectedIndex = Math.Max(0, Array.FindIndex(sites, x => x.Id == detail?.Request.LocationId));
        location.Enabled = detail is null;
        var search = StaffUi.Field(layout, "Barkod, SKU veya Ürün Adı", max: 80);
        var product = StaffUi.Choice(layout, "Ürün / Beden / Renk");
        var visible = new LabelControl { AccessibleName = "Ürün fiyatı ve stok", AutoSizeMode = LabelAutoSizeMode.Vertical };
        layout.Add(visible);
        var image = new PictureBox { Height = 100, SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "Ürün Görseli" };
        layout.Add(image);
        layout.Add(new LabelControl { Text = "Miktar" });
        var amount = NewStockRequestForm.Quantity(1, 10000, 1);
        amount.AccessibleName = "Sepet Miktarı";
        layout.Add(amount);
        StaffUi.Heading(layout, "Sepet");
        var grid = new GridControl { Height = 148, AccessibleName = "Sepet" };
        var view = new GridView();
        StockRequestsForm.ConfigureGrid(grid, view, ("Sku", "SKU"), ("Name", "Ürün"), ("Size", "Beden"), ("Color", "Renk"),
            ("Quantity", "Miktar"), ("UnitPrice", "Birim Fiyat (TL)"), ("Total", "Satır Toplamı (TL)"));
        layout.Add(grid);
        var estimate = new LabelControl { AccessibleName = "Tahmini Toplam", AutoSizeMode = LabelAutoSizeMode.Vertical };
        layout.Add(estimate);
        var status = new LabelControl { AccessibleName = "Arama Durumu", AutoSizeMode = LabelAutoSizeMode.Vertical };
        layout.Add(status);
        var controls = StaffUi.Actions(layout);
        var find = StaffUi.Button("Ürün Ara");
        var add = StaffUi.Button("Sepete Ekle / Güncelle");
        var update = StaffUi.Button("Seçili Miktarı Güncelle");
        var remove = StaffUi.Button("Seçili Ürünü Çıkar");
        var save = StaffUi.Button("Taslağı Kaydet", primary: true);
        var close = StaffUi.Button("Vazgeç");
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        controls.Controls.AddRange([find, add, update, remove, save, close]);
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
            controls.Enabled = false;
            location.Enabled = false;
            status.Text = "Ürünler yükleniyor…";
            try
            {
                var selected = sites[location.SelectedIndex].Id;
                results = await client.GetAsync<SaleProduct[]>($"{SalesWorkspace.Orders}/products?locationId={selected}&q={Uri.EscapeDataString(text)}");
                StaffUi.Fill(product, results.Select(x => $"{x.Sku} · {x.Name} · {x.Size} / {x.Color}"));
                if (results.Length > 0)
                {
                    var exact = Array.FindIndex(results, x => string.Equals(x.Barcode, text, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(x.Sku, text, StringComparison.OrdinalIgnoreCase));
                    product.SelectedIndex = Math.Max(0, exact);
                }
                status.Text = results.Length == 0 ? "Ürün bulunamadı." : $"{results.Length} ürün";
            }
            catch (Exception ex) { status.Text = "Arama tamamlanamadı."; StaffUi.Error(this, ex); }
            finally
            {
                searchInProgress = false;
                if (!IsDisposed) { controls.Enabled = true; location.Enabled = detail is null; }
            }
        }

        async Task ShowProductAsync()
        {
            var version = ++choice;
            image.Image?.Dispose();
            image.Image = null;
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
            }
            catch (Exception ex) when (ex is StaffApiException or ArgumentException)
            {
                if (!IsDisposed && version == choice) visible.Text += " · Görsel kullanılamıyor.";
            }
        }

        void RefreshCart()
        {
            grid.DataSource = _cart.ToArray();
            estimate.Text = $"Tahmini Toplam: {_cart.Sum(x => x.Total):N2} TL";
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

        find.Click += async (_, _) => await SearchAsync();
        search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await SearchAsync();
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
        FormClosed += (_, _) => image.Image?.Dispose();
        Shown += (_, _) => search.Focus();
    }

    private sealed record CartItem(int Id, string Sku, string Name, string Size, string Color, int Quantity, long PriceKurus)
    {
        public decimal UnitPrice => PriceKurus / 100m;
        public decimal Total => Quantity * PriceKurus / 100m;
    }
}
