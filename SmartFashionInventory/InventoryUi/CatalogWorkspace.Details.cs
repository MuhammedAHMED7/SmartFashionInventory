using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Columns;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.SalesUi;

namespace SmartFashionInventory.InventoryUi;

internal sealed partial class CatalogWorkspace
{
    private readonly SemaphoreSlim _imageSlots = new(3);

    private void ConnectDetails(View view, bool models = false)
    {
        var grid = view.Grid;
        var rows = view.Rows;
        var panel = new Panel { Dock = DockStyle.Right, Width = CrimsonTheme.Pixels(this, 326), Visible = false,
            AutoScroll = true, AccessibleName = "Ürün önizlemesi", Padding = new Padding(8) };
        CrimsonTheme.WithCard(panel);
        grid.Parent!.Controls.Add(panel);
        panel.SendToBack();
        view.Preview = panel;
        rows.OptionsView.ColumnAutoWidth = false;
        rows.OptionsSelection.EnableAppearanceFocusedCell = false;
        rows.OptionsCustomization.AllowColumnMoving = false;
        rows.OptionsCustomization.AllowQuickHideColumns = false;
        rows.OptionsMenu.EnableColumnMenu = false;
        rows.OptionsCustomization.AllowFilter = false;
        rows.OptionsCustomization.AllowGroup = false;
        foreach (GridColumn column in rows.Columns)
        {
            column.Width = CrimsonTheme.Pixels(this, column.FieldName switch
            {
                "HasImage" => 74, "SalePriceKurus" => 135, "Name" or "Product" => 205,
                "Size" => 68, "Color" => 90, "Sku" => 145, "Location" => 130, _ => 116
            });
            if (column.FieldName is "HasImage" or "SalePriceKurus") column.Fixed = FixedStyle.Left;
        }
        if (!models) rows.Columns["SalePriceKurus"].AppearanceCell.Font = CrimsonTheme.Strong;
        rows.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == "SalePriceKurus" && e.Value is long value) e.DisplayText = Price(value);
        };
        rows.RowStyle += (_, e) =>
        {
            if (e.RowHandle < 0 || e.RowHandle != rows.FocusedRowHandle) return;
            e.HighPriority = true;
            e.Appearance.BackColor = CrimsonTheme.Palette.Selected;
            e.Appearance.BackColor2 = CrimsonTheme.Palette.Selected;
            e.Appearance.ForeColor = CrimsonTheme.Palette.Text;
        };
        var thumbnails = new Dictionary<int, Bitmap?>();
        var generation = 0;
        void ClearPage()
        {
            generation++;
            foreach (var bitmap in thumbnails.Values) bitmap?.Dispose();
            thumbnails.Clear();
            panel.Hide();
            ClearPanel(panel);
        }
        grid.DataSourceChanged += (_, _) => ClearPage();
        grid.Disposed += (_, _) => ClearPage();
        rows.CustomDrawCell += (_, e) =>
        {
            if (e.Column.FieldName != "HasImage" || e.RowHandle < 0) return;
            e.Appearance.FillRectangle(e.Cache, e.Bounds);
            e.Handled = true;
            var row = rows.GetRow(e.RowHandle);
            if (row == null) return;
            var (id, site) = Key(row);
            if (e.CellValue is true && Has(InventoryPermissions.CatalogRead) && thumbnails.TryAdd(id, null))
                _ = ThumbnailAsync(id, site, generation);
            if (thumbnails.GetValueOrDefault(id) is { } image)
            {
                var size = Math.Min(e.Bounds.Height, e.Bounds.Width) - 4;
                if (size > 0) e.Cache.DrawImage(image, new Rectangle(e.Bounds.X + (e.Bounds.Width - size) / 2, e.Bounds.Y + 2, size, size));
            }
            else e.Appearance.DrawString(e.Cache, "  —", e.Bounds);
        };

        async Task ThumbnailAsync(int id, int? site, int page)
        {
            await _imageSlots.WaitAsync();
            try
            {
                if (page != generation || grid.IsDisposed) return;
                using var full = await ReadImageAsync($"/catalog/variants/{id}", site is int l ? $"?locationId={l}" : "", true);
                if (full == null || page != generation || grid.IsDisposed) return;
                var tile = new Bitmap(96, 96);
                using (var g = Graphics.FromImage(tile))
                {
                    var scale = Math.Min(96f / full.Width, 96f / full.Height);
                    var w = full.Width * scale;
                    var h = full.Height * scale;
                    g.DrawImage(full, (96-w)/2, (96-h)/2, w, h);
                }
                thumbnails[id] = tile;
                grid.Invalidate();
            }
            catch (Exception) { /* The SKU stays usable if the photo is unavailable. */ }
            finally { _imageSlots.Release(); }
        }

        if (models) return;
        rows.RowClick += (_, e) =>
        {
            if (e.RowHandle < 0 || e.Button != MouseButtons.Left || rows.GetRow(e.RowHandle) is not { } item) return;
            if (e.Clicks == 2) _ = RunAsync(() => ProductDetailsAsync(item));
            else Preview(view, item);
        };
        grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || rows.GetFocusedRow() is not { } item) return;
            e.SuppressKeyPress = true;
            _ = RunAsync(() => ProductDetailsAsync(item));
        };
    }

    private static void ClearPanel(Panel panel)
    {
        if (panel.IsDisposed) return;
        foreach (var child in panel.Controls.Cast<Control>().ToArray()) child.Dispose();
    }

    private (int Id, int? Location) Key(object row) => row switch
    {
        StockModel m => (m.PhotoId, SelectedSite),
        StockRow b => (b.ProductId,b.LocationId),
        _ => (((CatalogProduct)row).Id,SelectedSite)
    };

    private async void Preview(View view, object row)
    {
        var panel = view.Preview!;
        ClearPanel(panel);
        panel.Show();
        var pending = CrimsonTheme.Label("Ürün yükleniyor…");
        panel.Controls.Add(pending);
        try
        {
            var detail = await DescribeAsync(row);
            if (pending.IsDisposed || panel.IsDisposed) { detail.Dispose(); return; }
            pending.Dispose();
            detail.CloseAction = panel.Hide;
            panel.Controls.Add(detail);
        }
        catch (Exception error) { if (!pending.IsDisposed) pending.Text = StaffUi.ErrorMessage(error); }
    }

    internal async Task ShowProductAsync(int id, int? location)
    {
        var query = location is int site ? $"?locationId={site}" : "";
        var row = await Client.GetAsync<CatalogProduct>($"/catalog/variants/{id}" + query);
        if (!IsDisposed) await ProductDetailsAsync(row, location, fromHome: true);
    }

    private async Task ProductDetailsAsync(object row, int? site = null, bool fromHome = false)
    {
        using var detail = await DescribeAsync(row, true, site, fromHome);
        if (IsDisposed) return;
        using var dialog = new CrimsonForm { Text = "Ürün Detayları", ClientSize = new Size(620, 625),
            StartPosition = FormStartPosition.CenterParent, AutoScroll = true, Padding = new Padding(15) };
        detail.CloseAction = dialog.Close;
        dialog.Controls.Add(detail);
        dialog.ShowDialog(DialogOwner);
    }

    private async Task<ProductDetail> DescribeAsync(object row, bool full = false, int? site = null, bool fromHome = false)
    {
        var (id, location) = Key(row);
        if (fromHome) location = site;
        var path = $"/catalog/variants/{id}";
        var scope = location is int l ? $"locationId={l}" : "";
        var item = fromHome ? (CatalogProduct)row : Has(InventoryPermissions.CatalogRead)
            ? await Client.GetAsync<CatalogProduct>(path + "?" + scope) : null;
        var stock = row as StockRow;
        var detail = new ProductDetail();
        try
        {
            detail.Line(item?.Name ?? stock!.Product, CrimsonTheme.Strong);
            detail.Line(Price(item?.SalePriceKurus ?? stock!.SalePriceKurus), CrimsonTheme.Section);
            if (item?.HasImage == true)
            {
                var photo = await ReadImageAsync(path, "?" + scope, true);
                if (photo != null) detail.Photo(photo, full ? 220 : 112);
            }
            detail.Line($"{item?.Size ?? stock!.Size}  ·  {item?.Color ?? stock!.Color}  ·  {item?.Sku ?? stock!.Sku}");
            if (item != null) detail.Line($"Barkod: {item.Barcode ?? "—"}");
            var balances = Has(InventoryPermissions.InventoryRead)
                ? await AllPagesAsync<StockRow>($"/inventory/balances?productId={id}&{scope}") : [];
            if (item is { Active: true } && _cart != null && balances.Any(b => b.Available > 0))
            {
                var sites = await Client.GetAsync<WorkLocation[]>(SalesWorkspace.Orders + "/locations");
                var choices = balances.Where(b => b.Available > 0 && sites.Any(s => s.Id == b.LocationId)).ToArray();
                if (choices.Length > 0)
                    detail.Cart(choices, balance => _cart(new(balance.LocationId, new(item.Id, item.Sku, item.Name,
                        item.Size, item.Color, item.SalePriceKurus, balance.Available, item.HasImage))));
            }
            foreach (var b in balances)
                detail.Line($"{b.Location}  ·  {b.Available} adet{(b.LowStock ? "  ·  Kritik" : "")}", CrimsonTheme.Strong);
            if (balances.Length == 0) detail.Line("Görüntülenebilir stok kaydı yok.");
            if (item != null)
            {
                var variants = await AllPagesAsync<CatalogProduct>($"/catalog/variants?styleCode={Uri.EscapeDataString(item.StyleCode)}&{scope}");
                detail.Line("Bedenler: " + string.Join(", ", variants.Select(v => v.Size).Distinct()));
                detail.Line("Renkler: " + string.Join(", ", variants.Select(v => v.Color).Distinct()));
                detail.Line(item.Description ?? "Açıklama eklenmemiş.");
                detail.Line($"{item.Category}  ·  {item.Brand}  ·  {item.ProductType}  ·  {item.StyleCode}");
                if (full) detail.Line($"Ürün No: {id}  ·  {(item.Active ? "Aktif" : "Pasif")}  ·  Kayıt: {item.CreatedAt.ToLocalTime():dd.MM.yyyy}");
            }
            return detail;
        }
        catch { detail.Dispose(); throw; }
    }

    private async Task<T[]> AllPagesAsync<T>(string path)
    {
        List<T> values = [];
        for (var index = 1; ; index++)
        {
            var page = await Client.GetAsync<PageResult<T>>($"{path}&pageSize=100&page={index}");
            values.AddRange(page.Items);
            if (page.Items.Length == 0 || values.Count >= page.Total) return values.ToArray();
        }
    }

    private sealed class ProductDetail : TableLayoutPanel
    {
        internal Action? CloseAction;

        internal ProductDetail()
        {
            Dock = DockStyle.Top;
            AutoSize = true;
            ColumnCount = 1;
            ColumnStyles.Add(new(SizeType.Percent, 100));
            AccessibleName = "Ürün bilgileri";
            var close = StaffUi.Button("Kapat");
            close.Anchor = AnchorStyles.Right;
            close.Click += (_, _) => CloseAction?.Invoke();
            Controls.Add(close);
        }

        internal void Line(string text, Font? font = null)
        {
            var label = CrimsonTheme.Label(text, font ?? CrimsonTheme.Caption);
            label.Dock = DockStyle.Top;
            label.AutoSizeMode = LabelAutoSizeMode.Vertical;
            Controls.Add(label);
        }

        internal void Photo(Bitmap photo, int height)
        {
            var picture = new PictureBox { Dock = DockStyle.Top, Height = CrimsonTheme.Pixels(this, height),
                Image = photo, AccessibleName = "Ürün Görseli", SizeMode = PictureBoxSizeMode.Zoom };
            picture.Disposed += (_, _) => photo.Dispose();
            Controls.Add(picture);
        }

        internal void Cart(StockRow[] choices, Func<StockRow, Task> add)
        {
            var site = new ComboBoxEdit { Dock = DockStyle.Top, AccessibleName = "Satış konumu" };
            site.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            StaffUi.Fill(site, choices.Select(c => $"{c.Location}  ·  {c.Available} adet"));
            site.SelectedIndex = 0;
            if (choices.Length > 1) Controls.Add(site);
            else site.Dispose();
            var cart = StaffUi.Button("Sepete Ekle");
            CrimsonTheme.WithButton(cart, true, "sale");
            cart.Dock = DockStyle.Top;
            cart.Click += async (_, _) =>
            {
                var choice = choices.Length == 1 ? 0 : site.SelectedIndex;
                if (choice < 0) return;
                CloseAction?.Invoke();
                await add(choices[choice]);
            };
            Controls.Add(cart);
        }
    }
}
