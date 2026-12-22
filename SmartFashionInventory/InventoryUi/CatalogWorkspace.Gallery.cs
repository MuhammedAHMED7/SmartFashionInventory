using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.InventoryUi;

internal sealed partial class CatalogWorkspace
{
    private bool _gallery, _advanced, _arranging;
    private int? _restoreProduct;
    private CatalogProduct? _inspected;
    private SimpleButton? _toggle;
    private readonly ComboBoxEdit _order = Filter("Ürün sıralaması");
    private readonly List<Control> _galleryTools = [];
    private readonly List<Control> _extraFilters = [];
    private bool GalleryActive => _gallery && _products != null && tabs.SelectedTabPage == _products.Grid.Parent;
    private int D(int v) => CrimsonTheme.Pixels(this,v);

    private void InstallGalleryFilters()
    {
        if (_products == null) return;
        _extraFilters.AddRange(filters.Controls.Cast<Control>().Except([_site,_category,_size,_color,_search]));
        SetFilter(_order, ["Sırala", "Fiyat artan", "Fiyat azalan", "Ad A–Z", "Ad Z–A", "Son güncelleme"]);
        foreach (var choice in new[] { _category,_size,_color })
            choice.CustomDisplayText += (_,e) =>
            {
                if (GalleryActive && choice.Properties.Items.Count>0 && Equals(e.Value,choice.Properties.Items[0]))
                    e.DisplayText=choice.AccessibleName;
            };
        var more = AddButton(filters, "Fiyat ve filtreler", () =>
        {
            _advanced = !_advanced;
            ArrangeGallery();
            return Task.CompletedTask;
        });
        var clear = AddButton(filters, "Filtreleri temizle", async () =>
        {
            ResetFilters();
            _order.SelectedIndex = 0;
            SetGallerySort();
            await ReloadAsync();
        });
        clear.Text = "";
        clear.AutoSize = false;
        clear.MinimumSize = clear.Size = new Size(D(36), D(35));
        clear.ToolTip = "Filtreleri temizle";
        CrimsonTheme.WithButton(clear,icon:"refresh");
        var modes = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(8,0,0,0) };
        foreach (var mode in new[] { ("Kart görünümü","catalog"),("Tablo görünümü","menu") })
        {
            var button = new HomeAction(mode.Item1, mode.Item2, iconOnly:true, paint:(g,r,hot) =>
            {
                var chosen = mode.Item2 == "catalog";
                var p = CrimsonTheme.Palette;
                HomePaint.Box(g,r,chosen ? CrimsonTheme.Crimson : hot ? p.Selected : p.Card,p.Border,D(7));
                HomePaint.Icon(g,mode.Item2,chosen ? CrimsonTheme.Ivory : p.Text,(r.Width-D(19))/2,(r.Height-D(19))/2,D(19));
            }) { Size = new Size(D(44),D(36)), ToolTip = mode.Item1, Margin = Padding.Empty };
            button.Click += async (_,_) =>
            {
                if (mode.Item2=="menu") await RunAsync(ToggleGalleryAsync);
                else _productCards?.SelectNextControl(null,true,true,true,true);
            };
            modes.Controls.Add(button);
        }
        _galleryTools.AddRange([more,_order,clear,modes]);
        filters.Controls.AddRange(_galleryTools.ToArray());
        Control[] first = [_search,_site,_category,_size,_color,more,_order,clear,modes];
        for (int i=0; i<first.Length; i++) filters.Controls.SetChildIndex(first[i],i);
        foreach (var editor in new[] { _site,_category,_size,_color,_order })
        {
            editor.SelectedIndexChanged += async (_, _) =>
            {
                if (_busy || !_ready || _arranging || !GalleryActive) return;
                await RunAsync(async () =>
                {
                    if (editor == _order) SetGallerySort();
                    _page = 1;
                    await ReloadAsync();
                });
            };
        }
        _site.Width = D(146);
        _category.Width = D(139);
        _order.Width = D(129);
        _size.Width = D(116);
        _color.Width = D(106);
        _search.Width = D(148);
        filters.SetFlowBreak(modes,true);
        foreach (var editor in first.OfType<BaseEdit>())
        {
            editor.Properties.AutoHeight=false;
            editor.Height=D(36);
            editor.Margin=new Padding(D(3),0,D(3),D(3));
            editor.Properties.Appearance.Font=CrimsonTheme.Body;
        }
        tabs.SizeChanged += (_, _) => FitInspector();
    }

    private void SetGallerySort()
    {
        var view = _products!;
        view.Rows.ClearSorting();
        view.Sort = _order.SelectedIndex switch { 1 or 2 => "price", 3 or 4 => "name", 5 => "updated", _ => null };
        view.Desc = _order.SelectedIndex is 2 or 4 or 5;
    }

    private void FitInspector()
    {
        if (_products?.Preview is { } preview && GalleryActive)
            preview.Width = Math.Clamp(tabs.ClientSize.Width * 32 / 100,D(284),D(540));
    }

    private async Task ToggleGalleryAsync()
    {
        if (_products == null) return;
        var item = _products.Rows.GetFocusedRow() as CatalogProduct;
        _restoreProduct = item?.Id;
        _gallery = !_gallery;
        // A model page and an SKU page have different cardinalities.
        _page = 1;
        ArrangeGallery();
        await ReloadAsync();
    }

    private void ArrangeGallery()
    {
        if (_products == null || _productCards == null) return;
        _arranging = true;
        filters.SuspendLayout();
        actions.SuspendLayout();
        try
        {
            bool cards = GalleryActive;
            tabs.ShowTabHeader = cards ? DevExpress.Utils.DefaultBoolean.False : DevExpress.Utils.DefaultBoolean.True;
            foreach (var control in _galleryTools) control.Visible = cards;
            foreach (var control in _extraFilters) control.Visible = !cards || _advanced;
            _search.Visible = !cards || _profile?.Role.Code != "salesperson" || _advanced;
            if (!cards && tabs.SelectedTabPage is { } page && _views.TryGetValue(page,out var selected))
                _stockState.Visible = !selected.Low && (selected == _products || page.Text is "Stok Durumu" or "Beden ve Konum");
            if (tabs.SelectedTabPage != _products.Grid.Parent || _toggle == null) return;
            _products.Grid.Visible = !cards;
            _productCards.Visible = cards;
            ClearGallery();
            if (cards)
            {
                _productCards.BringToFront();
                FitInspector();
                _order.SelectedIndex = _products.Sort switch
                {
                    "price" => _products.Desc ? 2 : 1, "name" => _products.Desc ? 4 : 3, "updated" => 5, _ => 0
                };
            }
            else if (_products.Preview is { } preview) preview.Width = D(326);
            _toggle.Text = cards ? "Tablo Görünümü" : "Kart Görünümü";
            CrimsonTheme.WithButton(_toggle, icon:cards ? "menu" : "catalog");
            foreach (var button in actions.Controls.OfType<SimpleButton>())
            {
                button.Visible = !cards || button == _toggle || button.Text is "Önceki" or "Sonraki" or "Ürün Ekle" or "Ürün Düzenle" or "Yenile";
                button.Enabled = button.Text != "Bekleyen işlemi yinele" || _retry != null;
            }
        }
        finally
        {
            filters.ResumeLayout();
            actions.ResumeLayout();
            _arranging = false;
        }
    }

    private void RefreshGalleryFooter()
    {
        foreach (var button in actions.Controls.OfType<SimpleButton>())
        {
            if (button.Text == "Önceki") button.Enabled = _page > 1;
            if (button.Text == "Sonraki") button.Enabled = _page * PageSize < _total;
        }
    }

    private void ClearGallery()
    {
        _inspected = null;
        var panel = _products!.Preview!;
        panel.Hide();
        ClearPanel(panel);
    }

    private void SelectGalleryItem(CatalogProduct item)
    {
        if (!GalleryActive) return;
        var listing = _products!;
        listing.Rows.FocusedRowHandle = listing.Rows.LocateByValue(nameof(CatalogProduct.Id), item.Id);
        _productCards!.SelectProduct(item.Id);
        _ = InspectAsync(item, SelectedSite);
    }
}
