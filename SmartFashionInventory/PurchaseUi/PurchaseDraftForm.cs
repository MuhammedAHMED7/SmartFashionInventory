using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.PurchaseUi;

internal sealed class PurchaseDraftForm : CrimsonForm
{
    private readonly List<DraftItem> _items = [];
    internal SavePurchaseOrder? Result { get; private set; }

    internal PurchaseDraftForm(StaffApiClient client, PurchaseOptions options, PurchaseOrderDetail? detail)
    {
        Text = detail is null ? "Yeni Satın Alma Siparişi" : "Taslağı Düzenle";
        ClientSize = new Size(790, 760);
        MinimumSize = new Size(630, 560);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        var layout = StaffUi.Layout(this);
        var supplierTerm = StaffUi.Field(layout, "Tedarikçi Ara", max: 80);
        var supplier = StaffUi.Choice(layout, "Tedarikçi");
        var warehouse = StaffUi.Choice(layout, "Teslimat Konumu");
        StaffUi.Fill(warehouse, options.Warehouses.Select(x => x.Name));
        if (options.Warehouses.Length > 0)
            warehouse.SelectedIndex = Math.Max(0, Array.FindIndex(options.Warehouses, x => x.Id == detail?.Order.WarehouseId));
        var ordered = PickDate(layout, "Sipariş Tarihi", detail?.Order.OrderDate ?? DateOnly.FromDateTime(DateTime.Today));
        var expected = PickDate(layout, "Tahmini Teslimat Tarihi", detail?.Order.ExpectedDate, optional: true);
        var productTerm = StaffUi.Field(layout, "Ürün Adı, SKU veya Barkod", max: 80);
        var product = StaffUi.Choice(layout, "Bulunan Ürün");
        layout.Add(new LabelControl { Text = "Sipariş Miktarı" });
        var quantity = NewStockRequestForm.Quantity(1, 100_000, 1);
        quantity.AccessibleName = "Sipariş Miktarı";
        layout.Add(quantity);
        layout.Add(new LabelControl { Text = "Birim Alış Fiyatı (TL)" });
        var unit = new SpinEdit { AccessibleName = "Birim Alış Fiyatı (TL)" };
        unit.Properties.IsFloatValue = true;
        unit.Properties.MinValue = 0;
        unit.Properties.MaxValue = 10_000_000;
        unit.Properties.Increment = 0.01m;
        layout.Add(unit);
        var note = StaffUi.Field(layout, "Açıklama", max: 500);
        note.Text = detail?.Note ?? "";
        var grid = new GridControl { Height = 150, AccessibleName = "Sipariş Kalemleri" };
        var rows = new GridView();
        StockRequestsForm.ConfigureGrid(grid, rows, ("Sku", "SKU"), ("Name", "Ürün"), ("Quantity", "Miktar"), ("Price", "Birim (TL)"));
        layout.Add(grid);
        var status = new LabelControl { AutoSizeMode = LabelAutoSizeMode.Vertical };
        layout.Add(status);
        var buttons = StaffUi.Actions(layout);

        SupplierRow[] suppliers = detail is null ? [] : [new(detail.Order.SupplierId, "", detail.Order.Supplier, null, null, null, true)];
        PurchaseProduct[] products = [];
        LoadSuppliers(suppliers);
        if (detail is not null)
            _items.AddRange(detail.Items.Select(x => new DraftItem(x.ProductId, x.Sku, x.Name, x.Requested, x.UnitCostKurus)));
        grid.DataSource = _items.ToArray();

        async Task FindSuppliersAsync()
        {
            var response = await client.GetAsync<PageResult<SupplierRow>>(PurchaseWorkspace.SuppliersPath + "?active=true&q=" +
                Uri.EscapeDataString(supplierTerm.Text.Trim()));
            LoadSuppliers(response.Items);
            status.Text = suppliers.Length == 0 ? "Etkin tedarikçi bulunamadı." : $"{suppliers.Length} tedarikçi gösteriliyor.";
        }

        async Task FindProductsAsync()
        {
            if (productTerm.Text.Trim().Length < 2)
            { status.Text = "Ürün aramak için en az iki karakter girin."; return; }
            products = await client.GetAsync<PurchaseProduct[]>(PurchaseWorkspace.OrdersPath + "/products?q=" +
                Uri.EscapeDataString(productTerm.Text.Trim()));
            StaffUi.Fill(product, products.Select(x => $"{x.Sku} · {x.Name}"));
            if (products.Length > 0) product.SelectedIndex = 0;
            status.Text = products.Length == 0 ? "Ürün bulunamadı." : $"{products.Length} ürün bulundu.";
        }

        async Task SearchAsync(Func<Task> search)
        {
            if (!buttons.Enabled) return;
            buttons.Enabled = false;
            status.Text = "Yükleniyor…";
            try { await search(); }
            catch (Exception error) { status.Text = "Arama tamamlanamadı."; StaffUi.Error(this, error); }
            finally { if (!IsDisposed) buttons.Enabled = true; }
        }

        void LoadSuppliers(SupplierRow[] choices)
        {
            var selectedId = supplier.SelectedIndex >= 0 && supplier.SelectedIndex < suppliers.Length ? suppliers[supplier.SelectedIndex].Id : detail?.Order.SupplierId;
            suppliers = choices;
            StaffUi.Fill(supplier, choices.Select(x => $"{x.Code} {x.Company}".Trim()));
            if (choices.Length > 0) supplier.SelectedIndex = Math.Max(0, Array.FindIndex(choices, x => x.Id == selectedId));
        }

        void SaveItem()
        {
            if (product.SelectedIndex < 0 || product.SelectedIndex >= products.Length)
            { status.Text = "Ürün seçin."; return; }
            var selected = products[product.SelectedIndex];
            var cents = unit.Value * 100m;
            if (cents != decimal.Truncate(cents)) { status.Text = "Alış fiyatı en fazla iki ondalık basamak içerebilir."; return; }
            var index = _items.FindIndex(x => x.Id == selected.ProductId);
            if (index < 0 && _items.Count >= 50) { status.Text = "En fazla 50 ürün eklenebilir."; return; }
            var row = new DraftItem(selected.ProductId, selected.Sku, selected.Name, (int)quantity.Value, (long)cents);
            if (index < 0) _items.Add(row); else _items[index] = row;
            grid.DataSource = _items.ToArray();
            status.Text = "Sipariş kalemi kaydedildi.";
        }

        void Save()
        {
            if (supplier.SelectedIndex < 0 || warehouse.SelectedIndex < 0 || _items.Count == 0)
            { status.Text = "Tedarikçi, depo ve en az bir ürün seçin."; return; }
            var date = DateOnly.FromDateTime(ordered.Value);
            DateOnly? eta = expected.Checked ? DateOnly.FromDateTime(expected.Value) : null;
            if (eta < date) { status.Text = "Teslimat tarihi siparişten önce olamaz."; return; }
            Result = new SavePurchaseOrder(detail?.Version, suppliers[supplier.SelectedIndex].Id, options.Warehouses[warehouse.SelectedIndex].Id,
                date, eta, note.Text, _items.Select(x => new PurchaseOrderInputLine(x.Id, x.Quantity, x.UnitKurus)).ToArray());
            DialogResult = DialogResult.OK;
        }

        var findSupplier = StaffUi.Button("Tedarikçi Ara");
        var findProduct = StaffUi.Button("Ürün Ara");
        var add = StaffUi.Button("Kalemi Ekle / Güncelle");
        var remove = StaffUi.Button("Seçili Kalemi Çıkar");
        var save = StaffUi.Button("Taslağı Kaydet", primary: true);
        var close = StaffUi.Button("Vazgeç");
        close.DialogResult = DialogResult.Cancel;
        CancelButton = close;
        findSupplier.Click += async (_, _) => await SearchAsync(FindSuppliersAsync);
        findProduct.Click += async (_, _) => await SearchAsync(FindProductsAsync);
        add.Click += (_, _) => SaveItem();
        remove.Click += (_, _) =>
        {
            if (rows.GetFocusedRow() is DraftItem row) _items.Remove(row);
            grid.DataSource = _items.ToArray();
        };
        save.Click += (_, _) => Save();
        buttons.Controls.AddRange([findSupplier, findProduct, add, remove, save, close]);
        if (detail is null) Shown += async (_, _) => await SearchAsync(FindSuppliersAsync);
    }

    private static DateTimePicker PickDate(TableLayoutPanel layout, string label, DateOnly? value, bool optional = false)
    {
        layout.Add(new LabelControl { Text = label });
        var entry = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short, ShowCheckBox = optional, AccessibleName = label,
            Value = value?.ToDateTime(TimeOnly.MinValue) ?? DateTime.Today, Checked = !optional || value.HasValue
        };
        layout.Add(entry);
        return entry;
    }

    private sealed record DraftItem(int Id, string Sku, string Name, int Quantity, long UnitKurus)
    {
        public decimal Price => UnitKurus / 100m;
    }
}
