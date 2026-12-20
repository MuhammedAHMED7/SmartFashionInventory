using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.InventoryUi;

internal sealed partial class CatalogWorkspace
{
    private void AddProducts()
    {
        var listing = AddView<CatalogProduct>("Ürünler", "/catalog/variants", false, (panel, view) =>
        {
            if (IsManager)
                CrimsonTheme.WithButton(AddButton(panel, "Ürün Ekle", () => EditProductAsync(null, null)), primary: true, icon: "catalog");
            AddButton(panel, "Ürün Detayları", async () =>
            {
                if (Selected<CatalogProduct>(view) is { } item) await ProductDetailsAsync(item);
            });
            if (IsManager)
            {
                AddButton(panel, "Varyant Ekle", async () =>
                {
                    if (Selected<CatalogProduct>(view) is { } item) await EditProductAsync(null, item);
                });
                AddButton(panel, "Ürün Düzenle", async () =>
                {
                    if (Selected<CatalogProduct>(view) is { } item) await EditProductAsync(item, null);
                });
                AddButton(panel, "Varyant Düzenle", async () =>
                {
                    if (Selected<CatalogProduct>(view) is { } item) await EditProductAsync(item, null);
                });
                foreach (var caption in new[] { "Ürün Sil", "Varyant Sil", "Görsel Kaldır" })
                    AddButton(panel, caption, async () =>
                    {
                        if (Selected<CatalogProduct>(view) is { } item) await RemoveAsync(item, caption);
                    });
                AddButton(panel, "Görsel Yükle / Değiştir", async () =>
                {
                    if (Selected<CatalogProduct>(view) is { } item) await UploadAsync(item.Id);
                });
                AddButton(panel, "Arşivle / Etkinleştir", async () =>
                {
                    if (Selected<CatalogProduct>(view) is { } item) await ChangeStatusAsync(item);
                });
            }
            if (Has(InventoryPermissions.Propose))
                AddButton(panel, "Stok Düzeltme", async () =>
                {
                    if (Selected<CatalogProduct>(view) is { } item) await ProposeAsync(item.Id, null, null);
                });
        },
        (nameof(CatalogProduct.Id), "Ürün No", null), (nameof(CatalogProduct.Name), "Ürün Adı", "name"),
        (nameof(CatalogProduct.Sku), "SKU", "sku"), (nameof(CatalogProduct.Barcode), "Barkod", null),
        (nameof(CatalogProduct.Category), "Kategori", null), (nameof(CatalogProduct.Brand), "Marka", null),
        (nameof(CatalogProduct.ProductType), "Ürün Türü", null), (nameof(CatalogProduct.Size), "Beden", null),
        (nameof(CatalogProduct.Color), "Renk", null), (nameof(CatalogProduct.SalePriceKurus), "Satış Fiyatı", "price"),
        (nameof(CatalogProduct.Active), "Aktif", null));
        _products = listing;
        listing.Rows.OptionsSelection.EnableAppearanceFocusedCell = false;
        listing.Rows.RowStyle += (_, e) =>
        {
            if (e.RowHandle < 0 || e.RowHandle != listing.Rows.FocusedRowHandle) return;
            e.HighPriority = true;
            e.Appearance.BackColor = Color.FromArgb(185, 28, 53);
            e.Appearance.ForeColor = Color.White;
        };
        void SelectItem(CatalogProduct item)
        {
            listing.Rows.FocusedRowHandle = listing.Rows.LocateByValue(nameof(CatalogProduct.Id), item.Id);
            _productCards?.SelectProduct(item.Id);
        }
        listing.Rows.FocusedRowChanged += (_, _) =>
        {
            if (_productCards is { Visible: true }) _productCards.SelectProduct((listing.Rows.GetFocusedRow() as CatalogProduct)?.Id);
        };
        var cards = new ProductCards(Client, SelectItem, async item =>
        {
            SelectItem(item);
            await RunAsync(() => ProductDetailsAsync(item));
        }) { Dock = DockStyle.Fill, AutoScroll = true, Visible = false, AccessibleName = "Ürün Kartları" };
        _productCards = cards;
        listing.Grid.Parent!.Controls.Add(cards);
        listing.Rows.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(CatalogProduct.SalePriceKurus) && e.Value is long amount)
                e.DisplayText = Price(amount);
        };
    }

    private void AddStock(string title, bool low) =>
        AddView<StockRow>(title, "/inventory/balances", low, (panel, view) =>
        {
            if (Has(InventoryPermissions.Propose))
                AddButton(panel, "Stok Düzeltme", async () =>
                {
                    if (Selected<StockRow>(view) is { } item) await ProposeAsync(item.ProductId, item.LocationId, null);
                });
            if (IsManager)
                AddButton(panel, "Kritik Limit", async () =>
                {
                    if (Selected<StockRow>(view) is { } item) await LimitAsync(item);
                });
        },
        (nameof(StockRow.Sku), "SKU", "sku"), (nameof(StockRow.Product), "Ürün Adı", null),
        (nameof(StockRow.Location), "Konum", "location"), (nameof(StockRow.OnHand), "Mevcut Stok", "onHand"),
        (nameof(StockRow.Reserved), "Rezerve Stok", null), (nameof(StockRow.Available), "Kullanılabilir Stok", "available"),
        (nameof(StockRow.LowStockThreshold), "Kritik Stok Limiti", null), (nameof(StockRow.LowStock), "Stok Durumu", null));

    private void AddMovements()
    {
        var movement = AddView<StockMovementRow>("Stok Hareketleri", "/inventory/movements", false, (panel, view) =>
        {
            if (Has(InventoryPermissions.Propose))
                AddButton(panel, "Karşı Hareket İste", async () =>
                {
                    if (Selected<StockMovementRow>(view) is { } item)
                        await ProposeAsync(item.ProductId, item.LocationId, item);
                });
        },
        (nameof(StockMovementRow.Id), "Hareket No", null), (nameof(StockMovementRow.Sku), "SKU", null),
        (nameof(StockMovementRow.Product), "Ürün Adı", null), (nameof(StockMovementRow.Location), "Konum", null),
        (nameof(StockMovementRow.Kind), "Hareket Türü", null), (nameof(StockMovementRow.Delta), "Miktar", null),
        (nameof(StockMovementRow.Before), "Önceki Stok", null), (nameof(StockMovementRow.After), "Yeni Stok", null),
        (nameof(StockMovementRow.Actor), "Çalışan", null), (nameof(StockMovementRow.OccurredAt), "Zaman (UTC)", null),
        (nameof(StockMovementRow.Reason), "Gerekçe", null), (nameof(StockMovementRow.Reference), "İşlem Referansı", null),
        (nameof(StockMovementRow.Document), "Belge Referansı", null), (nameof(StockMovementRow.OriginalMovementId), "Asıl Hareket", null));
        movement.Rows.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(StockMovementRow.Kind))
                e.DisplayText = e.Value?.ToString() switch { "Opening" => "Açılış", "Adjustment" => "Düzeltme", "Correction" => "Karşı Hareket", _ => e.DisplayText };
        };
    }

    private void AddAdjustments()
    {
        var adjustment = AddView<StockAdjustmentRow>("Stok Düzeltme", "/inventory/adjustments", false, (panel, view) =>
        {
            AddButton(panel, "Düzeltme İste", () => ProposeAsync(null, null, null));
            if (Has(InventoryPermissions.Approve))
            {
                AddButton(panel, "Onayla", async () =>
                {
                    if (Selected<StockAdjustmentRow>(view) is { } item) await DecideAsync(item, true);
                });
                AddButton(panel, "Reddet", async () =>
                {
                    if (Selected<StockAdjustmentRow>(view) is { } item) await DecideAsync(item, false);
                });
            }
        },
        (nameof(StockAdjustmentRow.Id), "İstek No", null), (nameof(StockAdjustmentRow.Sku), "SKU", null),
        (nameof(StockAdjustmentRow.Location), "Konum", null), (nameof(StockAdjustmentRow.Delta), "Miktar", null),
        (nameof(StockAdjustmentRow.Reason), "Gerekçe", null), (nameof(StockAdjustmentRow.Status), "Durum", null),
        (nameof(StockAdjustmentRow.DecisionReason), "Karar Gerekçesi", null), (nameof(StockAdjustmentRow.MovementId), "Hareket No", null),
        (nameof(StockAdjustmentRow.ResultOnHand), "Son Stok", null));
        adjustment.Rows.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(StockAdjustmentRow.Status))
                e.DisplayText = e.Value?.ToString() switch { "Pending" => "Onay Bekliyor", "Approved" => "Onaylandı", "Rejected" => "Reddedildi", _ => e.DisplayText };
        };
    }

    private async Task EditProductAsync(CatalogProduct? item, CatalogProduct? template)
    {
        var original = item ?? template;
        using var editor = new StaffEditor(item is null ? "Ürün Ekle" : "Ürün Düzenle");
        editor.ClientSize = new Size(605, 650);
        var name = TextField(editor, "Ürün Adı", original?.Name, 160);
        var sku = TextField(editor, "SKU", item?.Sku, 48);
        var style = TextField(editor, "Model Kodu", original?.StyleCode, 48);
        var barcode = TextField(editor, "Barkod", item?.Barcode, 32);
        var type = TextField(editor, "Ürün Türü", original?.ProductType, 80);
        type.Properties.NullValuePrompt = "Alt kategori · Örneğin Gömlek";
        var category = Choice(editor, "Kategori", _options.Categories, original?.CategoryId);
        var brand = Choice(editor, "Marka", _options.Brands, original?.BrandId);
        var size = Choice(editor, "Beden", _options.Sizes, item?.SizeId);
        var color = Choice(editor, "Renk", _options.Colors, item?.ColorId);
        var price = TextField(editor, "Satış Fiyatı (TL)", original is null ? "0,00" : (original.SalePriceKurus / 100m).ToString("0.00", Turkish), 22);
        var purchase = original == null ? 0 : (await Client.GetAsync<CatalogCost>($"/catalog/variants/{original.Id}/cost")).Kurus;
        var cost = TextField(editor, "Alış Fiyatı (TL)", (purchase / 100m).ToString("0.00", Turkish), 22);
        byte[]? photo = null;
        var pick = StaffUi.Button(item?.HasImage == true ? "Görsel Değiştir" : "Görsel Yükle");
        pick.Click += async (_, _) =>
        {
            pick.Enabled = false;
            try
            {
                if (await PickImageAsync(editor) is { } data) { photo = data; pick.Text = "Görsel seçildi · Değiştir"; }
            }
            catch (Exception error) { StaffUi.Note(editor, StaffUi.ErrorMessage(error)); }
            finally { if (!pick.IsDisposed) pick.Enabled = true; }
        };
        editor.Fields.Add(pick);
        var description = TextField(editor, "Açıklama", original?.Description, 1000);
        if (!editor.Confirm(DialogOwner)) return;
        if (!decimal.TryParse(cost.Text, NumberStyles.Number, Turkish, out var paid) || paid is < 0 or > 1_000_000_000 || decimal.Truncate(paid * 100) != paid * 100 ||
            !decimal.TryParse(price.Text, NumberStyles.Number, Turkish, out var lira) || lira is < 0 or > 1_000_000_000
            || decimal.Truncate(lira * 100) != lira * 100 || category() is not int c || brand() is not int b ||
            size() is not int s || color() is not int colorId)
        {
            StaffUi.Note(this, "Kategori, marka, beden, renk ve geçerli alış ve satış fiyatları belirtin.");
            return;
        }
        var dto = new SaveCatalogProduct(style.Text, sku.Text, name.Text, barcode.Text, c, b, type.Text, s, colorId,
            description.Text, (long)(lira * 100), item?.Version, (long)(paid * 100), photo);
        _ = await Client.CommandAsync<CatalogProduct>(item is null ? HttpMethod.Post : HttpMethod.Put,
            item is null ? "/catalog/variants" : $"/catalog/variants/{item.Id}", dto);
        await ReloadAsync();
        status.Text = "Ürün kaydedildi.";
    }

    private async Task ProductDetailsAsync(CatalogProduct row)
    {
        var path = $"/catalog/variants/{row.Id}";
        var loc = SelectedSite is int id ? $"?locationId={id}" : "";
        var item = await Client.GetAsync<CatalogProduct>(path + loc);
        using var editor = new StaffEditor("Ürün Detayları");
        editor.ClientSize = new Size(610, 550);
        editor.Fields.Add(new LabelControl { Text = item.Name, AutoSizeMode = LabelAutoSizeMode.Vertical });
        editor.Fields.Add(new LabelControl { Text = $"Ürün No: {item.Id} · SKU: {item.Sku} · Model: {item.StyleCode}", AutoSizeMode = LabelAutoSizeMode.Vertical });
        editor.Fields.Add(new LabelControl { Text = $"{item.Category} · {item.Brand} · {item.ProductType} · {item.Size} · {item.Color} · {Price(item.SalePriceKurus)}",
            AutoSizeMode = LabelAutoSizeMode.Vertical });
        editor.Fields.Add(new LabelControl { Text = $"Barkod: {item.Barcode ?? "—"} · {(item.Active ? "Aktif" : "Pasif")}", AutoSizeMode = LabelAutoSizeMode.Vertical });
        editor.Fields.Add(new LabelControl { Text = $"Oluşturulma (UTC): {item.CreatedAt:u} · Güncelleme: {item.UpdatedAt:u}", AutoSizeMode = LabelAutoSizeMode.Vertical });
        editor.Fields.Add(new LabelControl { Text = item.Description ?? "", AutoSizeMode = LabelAutoSizeMode.Vertical });
        var picture = new PictureEdit { Height = 340, ReadOnly = true, AccessibleName = "Ürün Görseli" };
        picture.Properties.SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom;
        using var stored = await ReadImageAsync(path, loc, item.HasImage);
        using var placeholder = stored is null ? ProductPlaceholder() : null;
        picture.Image = stored ?? placeholder;
        if (stored is null) editor.Fields.Add(new LabelControl { Text = "Görsel bulunamadı." });
        editor.Fields.Add(picture);
        editor.Confirm(DialogOwner);
        picture.Image = null;
    }

    private static Bitmap ProductPlaceholder()
    {
        var bitmap = new Bitmap(120, 88);
        using var graphics = Graphics.FromImage(bitmap);
        using var outline = new Pen(CrimsonTheme.Crimson, 3);
        graphics.Clear(CrimsonTheme.Palette.Raised);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.DrawPolygon(outline,
        [
            new Point(43, 18), new Point(52, 18), new Point(60, 26), new Point(68, 18), new Point(77, 18),
            new Point(99, 39), new Point(86, 53), new Point(78, 47), new Point(78, 72), new Point(42, 72),
            new Point(42, 47), new Point(34, 53), new Point(21, 39)
        ]);
        return bitmap;
    }

    private async Task<Bitmap?> ReadImageAsync(string path, string loc, bool exists)
    {
        if (!exists) return null;
        try
        {
            var data = await Client.GetAsync<ProductImagePayload>(path + "/image" + loc);
            using var buffer = new MemoryStream(data.Png, writable: false);
            using var decoded = Image.FromStream(buffer, useEmbeddedColorManagement: false, validateImageData: true);
            return new Bitmap(decoded);
        }
        catch (StaffApiException error) when (error.Status == HttpStatusCode.NotFound) { return null; }
    }

    private static async Task<byte[]?> PickImageAsync(Form owner)
    {
        using var dialog = new OpenFileDialog { Filter = "PNG Görselleri (*.png)|*.png", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(owner) != DialogResult.OK) return null;
        await using var file = File.OpenRead(dialog.FileName);
        if (file.Length is < 45 or > 1_048_576) { StaffUi.Note(owner, "PNG boyutu en fazla 1 MB olmalıdır."); return null; }
        var bytes = new byte[file.Length];
        await file.ReadExactlyAsync(bytes);
        return bytes;
    }

    private async Task RemoveAsync(CatalogProduct item, string caption)
    {
        var image = caption == "Görsel Kaldır";
        var target = image ? "Yalnızca görsel kaldırılacak." : "Yalnızca seçilen SKU silinecek. Diğer varyantlar korunur.";
        if (XtraMessageBox.Show(this, $"{item.Name} · {item.Sku}\n{target} Devam edilsin mi?", caption,
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try
        {
            await Client.SendAsync(HttpMethod.Delete, $"/catalog/variants/{item.Id}{(image ? "/image" : "")}?version={item.Version}", new { });
        }
        catch (StaffApiException e) when (!image && e.Status == HttpStatusCode.Conflict && e.Message.Contains("arşiv", StringComparison.OrdinalIgnoreCase))
        {
            StaffUi.Note(this, "Stok veya işlem geçmişi korunmalıdır. Kalıcı silme yerine arşivleme kullanılabilir.");
            if (item.Active) await ChangeStatusAsync(item);
            return;
        }
        await ReloadAsync();
        status.Text = image ? "Görsel kaldırıldı." : "Seçilen SKU silindi.";
    }

    private async Task UploadAsync(int id)
    {
        if (await PickImageAsync(DialogOwner) is not { } bytes) return;
        await Client.SendAsync(HttpMethod.Put, $"/catalog/variants/{id}/image", new ProductImagePayload(bytes));
        await ReloadAsync();
        status.Text = "Görsel kaydedildi.";
    }

    private async Task ChangeStatusAsync(CatalogProduct product)
    {
        if (XtraMessageBox.Show(this, product.Active ? "Ürün arşivlensin mi?" : "Ürün yeniden etkinleştirilsin mi?", "Ürün Durumu", MessageBoxButtons.YesNo) != DialogResult.Yes)
            return;
        await Client.CommandAsync<CatalogProduct>(HttpMethod.Put, $"/catalog/variants/{product.Id}/status",
            new SetCatalogStatus(!product.Active, product.Version));
        await ReloadAsync();
        status.Text = "Ürün durumu güncellendi.";
    }

    private async Task EditChoiceAsync(string kind, CatalogChoice? item)
    {
        using var editor = new StaffEditor(ChoiceLabel(kind) + (item is null ? " Ekle" : " Düzenle"));
        var name = TextField(editor, "Ad", item?.Name, kind == "size" ? 32 : kind == "color" ? 50 : 80);
        var active = new CheckEdit { Text = "Aktif", Checked = item?.Active ?? true };
        editor.Fields.Add(active);
        if (!editor.Confirm(DialogOwner)) return;
        var route = "/catalog/lookups/" + kind + (item is null ? "" : $"/{item.Id}");
        await Client.CommandAsync<CatalogChoice>(item is null ? HttpMethod.Post : HttpMethod.Put, route, new SaveCatalogChoice(name.Text, active.Checked));
        await ReloadAsync();
        status.Text = "Katalog kaydı saklandı.";
    }

    private async Task ProposeAsync(int? productId, int? site, StockMovementRow? original)
    {
        if (_retry is not null) { StaffUi.Note(this, "Önce bekleyen işlemi yineleyin."); return; }
        using var editor = new StaffEditor("Stok Düzeltme İsteği");
        var product = TextField(editor, "Ürün No", productId?.ToString(), 10);
        var location = StaffUi.Choice(editor.Fields, "Çalışma Konumu");
        var sites = _options.Locations;
        StaffUi.Fill(location, sites.Select(x => x.Name));
        location.SelectedIndex = Array.FindIndex(sites, l => l.Id == (site ?? SelectedSite));
        var delta = TextField(editor, "Miktar Değişimi", original is null ? null : (-original.Delta).ToString(), 12);
        var reason = TextField(editor, "Gerekçe", null, 500);
        var document = TextField(editor, "Belge Referansı (isteğe bağlı)", null, 100);
        if (original is not null)
        {
            product.Properties.ReadOnly = true;
            location.Enabled = false;
            delta.Properties.ReadOnly = true;
        }
        if (!editor.Confirm(DialogOwner)) return;
        if (location.SelectedIndex < 0 || !int.TryParse(product.Text, out var id) || id <= 0 || !int.TryParse(delta.Text, out var amount))
        {
            StaffUi.Note(this, "Ürün, konum ve tamsayı miktar belirtin.");
            return;
        }
        var siteId = sites[location.SelectedIndex].Id;
        var balance = await Client.GetAsync<StockRow>($"/inventory/{siteId}/balances/{id}");
        if (XtraMessageBox.Show(this, $"{balance.Sku} · Mevcut {balance.OnHand} · Rezerve {balance.Reserved} · Değişim {amount}. İstek oluşturulsun mu?",
                "Stok Düzeltme", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        var dto = new ProposeStockAdjustment(id, siteId, amount, reason.Text, document.Text, original?.Id, balance.Version);
        var key = Guid.NewGuid();
        await IdempotentAsync(async () => _ = await Client.CommandAsync<StockAdjustmentRow>(HttpMethod.Post, "/inventory/adjustments", dto, key));
    }

    private async Task DecideAsync(StockAdjustmentRow row, bool approve)
    {
        if (_retry is not null) { StaffUi.Note(this, "Önce bekleyen işlemi yineleyin."); return; }
        using var editor = new StaffEditor(approve ? "Stok Düzeltmesini Onayla" : "Stok Düzeltmesini Reddet");
        editor.Fields.Add(new LabelControl { Text = $"{row.Sku} · {row.Location} · {row.Delta} · {row.Reason}",
            AutoSizeMode = LabelAutoSizeMode.Vertical });
        var reason = TextField(editor, "Karar Gerekçesi", null, 500);
        if (!editor.Confirm(DialogOwner)) return;
        var dto = new DecideStockAdjustment(approve, reason.Text);
        var key = Guid.NewGuid();
        await IdempotentAsync(async () => _ = await Client.CommandAsync<StockAdjustmentRow>(HttpMethod.Post,
            $"/inventory/adjustments/{row.Id}/decision", dto, key));
    }

    private async Task LimitAsync(StockRow row)
    {
        using var editor = new StaffEditor("Kritik Stok Limiti");
        var limit = TextField(editor, "Kritik Limit", row.LowStockThreshold.ToString(), 10);
        if (!editor.Confirm(DialogOwner)) return;
        if (!int.TryParse(limit.Text, out var value) || value < 0)
        {
            StaffUi.Note(this, "Pozitif veya sıfır bir tamsayı girin.");
            return;
        }
        await Client.CommandAsync<StockRow>(HttpMethod.Put, $"/inventory/{row.LocationId}/balances/{row.ProductId}/threshold",
            new SaveStockThreshold(value, row.Version));
        await ReloadAsync();
        status.Text = "Kritik limit kaydedildi.";
    }

    private static TextEdit TextField(StaffEditor editor, string label, string? value, int max)
    {
        var field = StaffUi.Field(editor.Fields, label, max: max);
        field.Text = value ?? "";
        return field;
    }

    private static Func<int?> Choice(StaffEditor editor, string label, CatalogChoice[] source, int? current)
    {
        var values = source.Where(item => item.Active || item.Id == current).ToArray();
        var field = StaffUi.Choice(editor.Fields, label);
        StaffUi.Fill(field, values.Select(item => item.Name));
        field.SelectedIndex = Array.FindIndex(values, item => item.Id == current);
        return () => field.SelectedIndex >= 0 ? values[field.SelectedIndex].Id : null;
    }

    private static string Price(long kuruş) => (kuruş / 100m).ToString("C2", Turkish);
}
