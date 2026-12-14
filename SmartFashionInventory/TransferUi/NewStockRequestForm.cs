using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.TransferUi;

internal sealed class NewStockRequestForm : CrimsonForm
{
    private readonly List<RequestedProduct> _items = [];
    internal OpenStockRequest? Value { get; private set; }

    internal NewStockRequestForm(StaffApiClient client, TransferOptions options)
    {
        Text = "Stok Talebi Oluştur";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(760, 700);
        MinimumSize = new Size(620, 530);
        StartPosition = FormStartPosition.CenterParent;
        var layout = StaffUi.Layout(this);
        var warehouse = StaffUi.Choice(layout, "Kaynak Depo");
        var destination = StaffUi.Choice(layout, "Hedef Reyon");
        StaffUi.Fill(warehouse, options.Warehouses.Select(x => x.Name));
        StaffUi.Fill(destination, options.Departments.Select(x => x.Name));
        if (options.Warehouses.Length > 0) warehouse.SelectedIndex = 0;
        if (options.Departments.Length > 0) destination.SelectedIndex = 0;
        var search = StaffUi.Field(layout, "Ürün Adı, SKU veya Barkod", max: 80);
        var products = StaffUi.Choice(layout, "Bulunan Ürün");
        var quantity = Quantity(1, 100_000, 1);
        layout.Add(new LabelControl { Text = "İstenen Miktar" });
        layout.Add(quantity);
        var note = StaffUi.Field(layout, "Not", max: 500);
        var grid = new GridControl { Height = 185, AccessibleName = "Talep Kalemleri" };
        var rows = new GridView();
        StockRequestsForm.ConfigureGrid(grid, rows, (nameof(RequestedProduct.Sku), "SKU"), (nameof(RequestedProduct.Name), "Ürün"),
            (nameof(RequestedProduct.Quantity), "Miktar"));
        layout.Add(grid);
        var status = new LabelControl { AutoSizeMode = LabelAutoSizeMode.Vertical };
        layout.Add(status);
        var buttons = StaffUi.Actions(layout);
        var find = StaffUi.Button("Ürün Ara");
        var add = StaffUi.Button("Ürün Ekle");
        var remove = StaffUi.Button("Seçili Ürünü Çıkar");
        var save = StaffUi.Button("Taslağı Kaydet", primary: true);
        var close = StaffUi.Button("Vazgeç");
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        buttons.Controls.AddRange([find, add, remove, save, close]);
        TransferProduct[] results = [];

        async Task SearchAsync()
        {
            if (!find.Enabled || warehouse.SelectedIndex < 0) return;
            if (search.Text.Trim().Length < 2) { status.Text = "Aramak için en az iki karakter girin."; return; }
            buttons.Enabled = false;
            status.Text = "Ürünler yükleniyor…";
            try
            {
                results = await client.GetAsync<TransferProduct[]>("/stock-requests/products?warehouseId=" +
                    options.Warehouses[warehouse.SelectedIndex].Id + "&q=" + Uri.EscapeDataString(search.Text.Trim()));
                StaffUi.Fill(products, results.Select(x => $"{x.Sku} · {x.Name}"));
                if (results.Length > 0) products.SelectedIndex = 0;
                status.Text = results.Length == 0 ? "Ürün bulunamadı." : $"{results.Length} ürün";
            }
            catch (Exception error)
            {
                status.Text = "Ürünler alınamadı.";
                StaffUi.Error(this, error);
            }
            finally { if (!IsDisposed) buttons.Enabled = true; }
        }
        find.Click += async (_, _) => await SearchAsync();
        search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await SearchAsync();
        };
        add.Click += (_, _) =>
        {
            if (products.SelectedIndex < 0 || products.SelectedIndex >= results.Length) { status.Text = "Ürün seçin."; return; }
            var product = results[products.SelectedIndex];
            if (_items.Count >= 50 || _items.Any(x => x.ProductId == product.ProductId))
            { status.Text = "Her SKU bir kez eklenir. En fazla 50 ürün seçin."; return; }
            _items.Add(new RequestedProduct(product.ProductId, product.Sku, product.Name, (int)quantity.Value));
            grid.DataSource = _items.ToArray();
            status.Text = "Ürün talebe eklendi.";
        };
        remove.Click += (_, _) =>
        {
            if (rows.GetFocusedRow() is not RequestedProduct product) return;
            _items.Remove(product);
            grid.DataSource = _items.ToArray();
            status.Text = "Ürün talepten çıkarıldı.";
        };
        save.Click += (_, _) =>
        {
            if (_items.Count == 0 || warehouse.SelectedIndex < 0 || destination.SelectedIndex < 0)
            { status.Text = "Depo, reyon ve en az bir ürün seçin."; return; }
            Value = new OpenStockRequest(options.Warehouses[warehouse.SelectedIndex].Id, options.Departments[destination.SelectedIndex].Id,
                note.Text, _items.Select(x => new TransferQuantity(x.ProductId, x.Quantity)).ToArray());
            DialogResult = DialogResult.OK;
        };
    }

    internal static SpinEdit Quantity(int min, int max, int initial)
    {
        var quantity = new SpinEdit { Value = initial };
        quantity.Properties.IsFloatValue = false;
        quantity.Properties.MinValue = min;
        quantity.Properties.MaxValue = max;
        return quantity;
    }

    private sealed record RequestedProduct(int ProductId, string Sku, string Name, int Quantity);
}
