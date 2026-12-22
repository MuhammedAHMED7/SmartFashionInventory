using System.Globalization;
using System.Net;
using DevExpress.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.InventoryUi;

internal sealed partial class CatalogWorkspace : CrimsonForm
{
    private int PageSize => GalleryActive ? CollectionIndex>=0 ? 5 : 6 : 25;
    private CollectionBanner? _collection;
    private int CollectionIndex => !GalleryActive ? -1 : _category.Text switch { "Erkek"=>0,"Kadın"=>1,"Çocuk"=>2,_=>-1 };
    private void ShowCollection()
    {
        var index=CollectionIndex;
        if(index<0) { _collection?.Hide(); return; }
        if(_collection==null)
        {
            _collection=new CollectionBanner {Dock=DockStyle.Top};
            Controls.Add(_collection);
            _collection.SendToBack();
            void ResizeBanner()=>_collection.Height=CrimsonTheme.Pixels(this,Height>CrimsonTheme.Pixels(this,720)?134:86);
            Resize+=(_,_)=>ResizeBanner();
            ResizeBanner();
        }
        _collection.Set(index,_category.Text+" koleksiyonu");
        _collection.Show();
    }
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private readonly StaffApiClient? _client;
    private readonly StaffProfile? _profile;
    private readonly Dictionary<XtraTabPage, View> _views = [];
    private readonly TextEdit _search = new() { AccessibleName = "Ürün adı veya SKU", Width = 165 };
    private readonly ComboBoxEdit _site = Filter("Konum");
    private readonly ComboBoxEdit _category = Filter("Kategori");
    private readonly ComboBoxEdit _type = Filter("Alt kategori");
    private readonly ComboBoxEdit _stockState = Filter("Stok filtresi");
    private readonly FlowLayoutPanel _categories = new() { AutoSize = true, Margin = Padding.Empty, AccessibleName = "Kategori kartları" };
    private readonly TextEdit _min = Price("En az ₺"), _max = Price("En çok ₺");
    private CategorySummary[] _summary = [];
    private int? _summarySite;
    private readonly ComboBoxEdit _brand = Filter("Marka");
    private readonly ComboBoxEdit _size = Filter("Beden");
    private readonly ComboBoxEdit _color = Filter("Renk");
    private readonly ComboBoxEdit _state = Filter("Ürün durumu");
    private CatalogOptions _options = new([], [], [], [], []);
    private int _page = 1;
    private int _total;
    private bool _busy;
    private bool _ready;
    private Func<Task>? _retry;
    private ProductCards? _productCards;
    private View? _products;

    public CatalogWorkspace()
    {
        InitializeComponent();
        DesktopLayout.StyleToolbar(filters);
    }

    // Requests can arrive while the embedded form is still loading its filter options.
    private (string Query, bool Low, int? Category)? _pendingSearch;

    internal void FindProducts(string query, bool low, int? category = null)
    {
        _pendingSearch = (query.Trim(), low, category);
        if (_ready && !_busy) _ = RunAsync(ApplySearchAsync);
    }

    private async Task ApplySearchAsync()
    {
        if (_pendingSearch is not { } search) return;
        _pendingSearch = null;
        var target = search.Low ? _views.FirstOrDefault(x => x.Value.Low).Key : _products?.Grid.Parent;
        if (target is not XtraTabPage page) return;
        tabs.SelectedTabPage = page;
        ResetFilters();
        if (search.Category is int category)
        {
            _gallery=true;
            _category.SelectedIndex=Array.FindIndex(_options.Categories,x=>x.Id==category)+1;
            ShowCategories();
        }
        _search.Text = search.Query;
        await SwitchPageAsync();
        if (!IsDisposed && !search.Low) BeginInvoke(() => { if (Visible) { _search.Focus(); _search.SelectAll(); } });
    }

    private void ResetFilters()
    {
        _search.Text = _min.Text = _max.Text = "";
        _styleFilter = null;
        foreach (var field in new[] { _category, _site, _type, _brand, _size, _color, _state, _stockState }) field.SelectedIndex = 0;
        _page = 1;
        ShowCategories();
    }
    private readonly Func<SalesUi.SizeGuideSelection?, Task>? _cart;

    internal CatalogWorkspace(StaffApiClient client, StaffProfile profile, bool stockFirst = false,
        Func<SalesUi.SizeGuideSelection?, Task>? cart = null) : this()
    {
        _gallery = !stockFirst;
        _cart = cart;
        _client = client;
        _profile = profile;
        _search.Properties.NullValuePrompt = "Ad, SKU, barkod";
        if (Has(InventoryPermissions.CatalogRead))
        {
            filters.Controls.Add(_categories);
            filters.SetFlowBreak(_categories, true);
        }
        foreach (var control in new Control[] { _search, _site, _category, _type, _brand, _size, _color, _state, _stockState, _min, _max })
            filters.Controls.Add(control);
        SetFilter(_stockState, ["Tüm stoklar", "Kritik stok", "Eşik üstü"]);
        SetFilter(_state, ["Tüm durumlar", "Aktif", "Pasif"]);
        CrimsonTheme.WithButton(AddButton(filters, "Ara / Filtrele", async () => { _page = 1; await ReloadAsync(); }), icon: "search");
        _category.SelectedIndexChanged += (_, _) => { if (_ready && !_busy) ShowCategories(); };
        AddButton(filters, "Temizle", async () =>
        {
            ResetFilters();
            await ReloadAsync();
        });
        _search.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            await RunAsync(async () => { _page = 1; await ReloadAsync(); });
        };

        if (Has(InventoryPermissions.CatalogRead))
            AddProducts();
        if (Has(InventoryPermissions.ManageCatalog))
        {
            AddChoices("Kategoriler", "category");
            AddChoices("Markalar", "brand");
            AddChoices("Bedenler ve Renkler", "size", "color");
        }
        if (Has(InventoryPermissions.InventoryRead))
        {
            AddModels("Stok Durumu",false);
            AddStock("Beden ve Konum", false);
            AddMovements();
            AddModels("Kritik Stok",true);
        }
        if (Has(InventoryPermissions.Propose))
            AddAdjustments();

        if (stockFirst && tabs.TabPages.Cast<XtraTabPage>().FirstOrDefault(x => x.Text == "Stok Durumu") is { } stock)
            tabs.SelectedTabPage = stock;

        InstallGalleryFilters();
        Shown += async (_, _) => await RunAsync(async () =>
        {
            await RefreshOptionsAsync();
            _ready = true;
            if (_pendingSearch != null) await ApplySearchAsync();
            else await SwitchPageAsync();
        });
        tabs.SelectedPageChanged += async (_, _) => await RunAsync(SwitchPageAsync);
    }

    private StaffApiClient Client => _client ?? throw new InvalidOperationException("Sunucu istemcisi tanımlı değil.");
    private bool Has(string permission) => _profile?.Permissions.Contains(permission, StringComparer.Ordinal) == true;
    private bool IsManager => Has(InventoryPermissions.ManageCatalog);

    private async Task RefreshOptionsAsync()
    {
        _options = await Client.GetAsync<CatalogOptions>("/catalog/options");
        SetFilter(_site, new[] { "Tüm konumlar" }.Concat(_options.Locations.Select(x => x.Name)));
        LookupFilter(_category, "Tüm kategoriler", _options.Categories);
        LookupFilter(_brand, "Tüm markalar", _options.Brands);
        LookupFilter(_size, "Tüm bedenler", _options.Sizes);
        LookupFilter(_color, "Tüm renkler", _options.Colors);
        await LoadCategoriesAsync();
    }

    private async Task LoadCategoriesAsync()
    {
        _type.Visible = Has(InventoryPermissions.CatalogRead) && (!GalleryActive || _advanced);
        if (!Has(InventoryPermissions.CatalogRead)) return;
        _summary = await Client.GetAsync<CategorySummary[]>("/catalog/categories" +
            (SelectedSite is int site ? $"?locationId={site}" : ""));
        _summarySite = SelectedSite;
        ShowCategories();
    }

    private void ShowCategories()
    {
        var selected = Selection(_category, _options.Categories, x => x.Id);
        SetFilter(_type, new[] { "Tüm alt kategoriler" }.Concat(_summary.Where(x => selected == null || x.CategoryId == selected)
            .SelectMany(x => x.Types).Distinct().OrderBy(x => x)));
        _type.Width = 155;
        _categories.SuspendLayout();
        foreach (var child in _categories.Controls.Cast<Control>().ToArray()) child.Dispose();
        foreach (var name in new[] { "Erkek", "Kadın", "Çocuk" })
        {
            var index = Array.FindIndex(_options.Categories, x => x.Name == name);
            if (index < 0) continue;
            var category = _options.Categories[index];
            var count = _summary.FirstOrDefault(x => x.CategoryId == category.Id)?.Models ?? 0;
            var button = StaffUi.Button($"{name}   ·   {count} ürün");
            var chosen = selected == category.Id;
            button.AccessibleName = name + (chosen ? " seçili" : " kategorisi");
            button.MinimumSize = new Size(CrimsonTheme.Pixels(this, 164), CrimsonTheme.Pixels(this, 44));
            CrimsonTheme.WithButton(button, chosen, name switch { "Erkek" => "shirt", "Kadın" => "dress", _ => "star" });
            button.Click += async (_, _) => await RunAsync(async () =>
            {
                _category.SelectedIndex = chosen ? 0 : index + 1;
                _type.SelectedIndex = 0;
                _page = 1;
                ShowCategories();
                await ReloadAsync();
            });
            _categories.Controls.Add(button);
        }
        _categories.ResumeLayout();
    }

    private static TextEdit Price(string label)
    {
        var field = new TextEdit { AccessibleName = label, Width = 96 };
        field.Properties.NullValuePrompt = label;
        field.Properties.MaxLength = 12;
        return field;
    }

    private static void LookupFilter(ComboBoxEdit input, string all, CatalogChoice[] options) =>
        SetFilter(input, new[] { all }.Concat(options.Select(x => x.Name)));

    private static void SetFilter(ComboBoxEdit editor, IEnumerable<string> names)
    {
        var previous = editor.Text;
        StaffUi.Fill(editor, names);
        var index = editor.Properties.Items.IndexOf(previous);
        editor.SelectedIndex = Math.Max(0, index);
    }

    private static ComboBoxEdit Filter(string label)
    {
        var field = new ComboBoxEdit { AccessibleName = label, Width = 123 };
        field.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        return field;
    }

    private static int? Selection<T>(ComboBoxEdit editor, T[] options, Func<T, int> id) =>
        editor.SelectedIndex > 0 && editor.SelectedIndex <= options.Length ? id(options[editor.SelectedIndex - 1]) : null;

    private int? SelectedSite => Selection(_site, _options.Locations, x => x.Id);

    private string Query(View view)
    {
        var q = new List<string> { $"page={_page}", $"pageSize={PageSize}" };
        if (GalleryActive) q.Add("byStyle=true");
        if (view == _breakdown && _styleFilter != null) q.Add("styleCode="+Uri.EscapeDataString(_styleFilter));
        if (_search.Text.Trim() is { Length: > 0 } term) q.Add("q=" + Uri.EscapeDataString(term));
        void Put(string key, int? id) { if (id.HasValue) q.Add($"{key}={id.Value}"); }
        Put("locationId", SelectedSite);
        Put("categoryId", Selection(_category, _options.Categories, x => x.Id));
        Put("brandId", Selection(_brand, _options.Brands, x => x.Id));
        Put("sizeId", Selection(_size, _options.Sizes, x => x.Id));
        Put("colorId", Selection(_color, _options.Colors, x => x.Id));
        if (_state.SelectedIndex > 0) q.Add(_state.SelectedIndex == 1 ? "active=true" : "active=false");
        if (_type.SelectedIndex > 0) q.Add("productType=" + Uri.EscapeDataString(_type.Text));
        foreach (var (field, key) in new[] { (_min, "minKurus"), (_max, "maxKurus") })
        {
            if (string.IsNullOrWhiteSpace(field.Text)) continue;
            if (!decimal.TryParse(field.Text.Trim().Replace('.', ','), NumberStyles.AllowDecimalPoint, Turkish, out var price)
                || price < 0 || decimal.Round(price, 2) != price)
                throw new StaffApiException(HttpStatusCode.BadRequest, "Fiyatı 125,50 biçiminde girin.");
            q.Add($"{key}={(long)(price * 100)}");
        }
        if (view.Low) q.Add("low=true");
        else if ((GalleryActive || _stockState.Visible) && _stockState.SelectedIndex > 0) q.Add(_stockState.SelectedIndex == 1 ? "low=true" : "low=false");
        if (view.Sort is not null) q.Add($"sort={view.Sort}&desc={view.Desc.ToString().ToLowerInvariant()}");
        else if (view == _products && _type.SelectedIndex <= 0) q.Add("sort=collection");
        return "?" + string.Join('&', q);
    }

    private async Task SwitchPageAsync()
    {
        if (!_ready || tabs.SelectedTabPage is not { } tab || !_views.TryGetValue(tab, out var view)) return;
        _page = 1;
        filters.Visible = view.Paginated;
        _stockState.Visible = !view.Low && (view == _products || tab.Text == "Stok Durumu");
        foreach (var control in actions.Controls.Cast<Control>().ToArray()) control.Dispose();
        view.Commands(actions);
        if (view.Paginated)
        {
            AddButton(actions, "Önceki", async () => { if (_page > 1) { _page--; await ReloadAsync(); } });
            AddButton(actions, "Sonraki", async () => { if (_page * PageSize < _total) { _page++; await ReloadAsync(); } });
        }
        if (view == _products && _productCards != null)
        {
            var toggle = AddButton(actions, "Kart Görünümü", ToggleGalleryAsync);
            toggle.AccessibleName = "Ürün görünümünü değiştir";
            _toggle = toggle;
        }
        AddButton(actions, "Yenile", ReloadAsync);
        var retry = AddButton(actions, "Bekleyen işlemi yinele", RetryAsync);
        retry.Enabled = _retry is not null;
        ArrangeGallery();
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        if (!_ready || tabs.SelectedTabPage is not { } tab || !_views.TryGetValue(tab, out var view)) return;
        if (view.Paginated && _summarySite != SelectedSite) await LoadCategoriesAsync();
        var (rows, total) = await view.Read(Query(view));
        if (IsDisposed) return;
        ShowCollection();
        var previous = view.Rows.GetFocusedRow() as CatalogProduct;
        view.Grid.DataSource = rows;
        if (previous != null && rows is CatalogProduct[] list && list.Any(p => p.Id == previous.Id))
            view.Rows.FocusedRowHandle = view.Rows.LocateByValue(nameof(CatalogProduct.Id), previous.Id);
        if (GalleryActive && _productCards is { } cards && rows is CatalogProduct[] products)
        {
            cards.Collection = CollectionIndex>=0;
            cards.Bind(products, Has(InventoryPermissions.InventoryRead) ? SelectedSite : null);
            var selected = products.FirstOrDefault(p => p.Id == _restoreProduct) ??
                products.FirstOrDefault(p => p.Id == previous?.Id) ?? products.FirstOrDefault();
            if (selected != null && (!cards.Collection || _restoreProduct.HasValue)) SelectGalleryItem(selected);
            else ClearGallery();
        }
        if (!GalleryActive && _restoreProduct is int restore && rows is CatalogProduct[] result && result.Any(x => x.Id == restore))
            view.Rows.FocusedRowHandle = view.Rows.LocateByValue(nameof(CatalogProduct.Id), restore);
        _restoreProduct = null;
        _total = total;
        if (rows is StockModel[])
        {
            status.Text = total == 0 ? "Eşleşen model yok." :
                $"Sayfa {_page} · {total} model   |   Beden ve renk: stokta / tanımlı   |   Seçili konumlarda model toplamı · Ayrıntı için çift tıklayın.";
            return;
        }
        if (GalleryActive) RefreshGalleryFooter();
        status.Text = total == 0 ? "Kayıt bulunamadı." : view.Paginated
            ? GalleryActive ? $"{(_page-1)*PageSize+1}–{(_page-1)*PageSize+rows.Length} / {total} model"
                : $"Sayfa {_page} · {rows.Length} gösterilen · {total} sonuç" : $"{total} sonuç";
        if (view==_breakdown && _styleFilter!=null) status.Text = $"Model: {_styleFilter} · {status.Text} · Tüm modeller için Temizle";
    }

    private View AddView<T>(string title, string path, bool low, Action<FlowLayoutPanel, View> commands,
        params (string Field, string Caption, string? Sort)[] columns)
    {
        var tab = new XtraTabPage { Text = title };
        var grid = new GridControl { Dock = DockStyle.Fill, AccessibleName = title };
        var rows = new GridView(grid);
        grid.MainView = rows;
        grid.ViewCollection.Add(rows);
        rows.OptionsBehavior.Editable = false;
        rows.OptionsView.ShowGroupPanel = false;
        var view = new View(grid, rows, async query =>
        {
            var data = await Client.GetAsync<PageResult<T>>(path + query);
            return (data.Items, data.Total);
        }, p => commands(p, _views[tab]), low, true);
        foreach (var (field, label, sort) in columns)
        {
            var column = rows.Columns.AddVisible(field, label);
            column.Tag = sort;
            column.OptionsColumn.AllowSort = sort is null ? DevExpress.Utils.DefaultBoolean.False : DevExpress.Utils.DefaultBoolean.True;
        }
        rows.EndSorting += async (_, _) =>
        {
            var sort = rows.SortInfo.Count == 1 ? rows.SortInfo[0] : null;
            var key = sort?.Column.Tag as string;
            var desc = sort?.SortOrder == ColumnSortOrder.Descending;
            if (!_ready || _busy || (view.Sort == key && view.Desc == desc)) return;
            (view.Sort, view.Desc) = (key, desc);
            await RunAsync(async () => { _page = 1; await ReloadAsync(); });
        };
        tab.Controls.Add(grid);
        _views.Add(tab, view);
        tabs.TabPages.Add(tab);
        return view;
    }

    private void AddChoices(string title, params string[] kinds)
    {
        var tab = new XtraTabPage { Text = title };
        var grid = new GridControl { Dock = DockStyle.Fill };
        var rows = new GridView(grid);
        grid.MainView = rows;
        grid.ViewCollection.Add(rows);
        rows.OptionsBehavior.Editable = false;
        rows.OptionsView.ShowGroupPanel = false;
        rows.Columns.AddVisible(nameof(CatalogChoice.Name), "Ad");
        rows.Columns.AddVisible(nameof(CatalogChoice.Kind), "Tür");
        rows.Columns.AddVisible(nameof(CatalogChoice.Active), "Aktif");
        var view = new View(grid, rows, async _ =>
        {
            await RefreshOptionsAsync();
            var source = kinds.SelectMany(k => k switch
            {
                "category" => _options.Categories, "brand" => _options.Brands, "size" => _options.Sizes, _ => _options.Colors
            }).ToArray();
            return (source, source.Length);
        }, buttons =>
        {
            foreach (var kind in kinds)
                AddButton(buttons, ChoiceLabel(kind) + " Ekle", () => EditChoiceAsync(kind, null));
            AddButton(buttons, "Düzenle", async () =>
            {
                if (Selected<CatalogChoice>(_views[tab]) is { } item) await EditChoiceAsync(item.Kind, item);
            });
        }, false, false);
        tab.Controls.Add(grid);
        _views.Add(tab, view);
        tabs.TabPages.Add(tab);
    }

    private static string ChoiceLabel(string kind) => kind switch
    {
        "category" => "Kategori", "brand" => "Marka", "size" => "Beden", _ => "Renk"
    };

    private SimpleButton AddButton(FlowLayoutPanel parent, string caption, Func<Task> action)
    {
        var button = StaffUi.Button(caption);
        button.Click += async (_, _) => await RunAsync(action);
        parent.Controls.Add(button);
        return button;
    }

    private T? Selected<T>(View view) where T : class
    {
        if (view.Rows.GetFocusedRow() is T item) return item;
        StaffUi.Note(this, "Bir kayıt seçin.");
        return null;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        filters.Enabled = actions.Enabled = tabs.Enabled = false;
        status.Text = "Yükleniyor…";
        try { await action(); }
        catch (Exception error) when (!IsDisposed)
        {
            status.Text = error is StaffApiException api ? api.Message : "İşlem tamamlanamadı.";
            StaffUi.Error(this, error);
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                filters.Enabled = actions.Enabled = tabs.Enabled = true;
                foreach (Control control in actions.Controls)
                    if (control.Text == "Bekleyen işlemi yinele") { control.Enabled = _retry is not null; control.Visible = !GalleryActive || _retry != null; }
                if (status.Text == "Yükleniyor…") status.Text = "Hazır.";
                if (_ready && _pendingSearch != null) BeginInvoke(() => _ = RunAsync(ApplySearchAsync));
            }
        }
    }

    private async Task IdempotentAsync(Func<Task> command)
    {
        if (_retry is not null)
        {
            StaffUi.Note(this, "Önce sonucu belirsiz olan işlemi yineleyin.");
            return;
        }
        _retry = command;
        await RetryAsync();
    }

    private async Task RetryAsync()
    {
        var retry = _retry;
        if (retry is null) return;
        try { await retry(); _retry = null; }
        catch (StaffApiException error) when (error.Status is HttpStatusCode.RequestTimeout or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.BadGateway or HttpStatusCode.InternalServerError)
        {
            status.Text = "İşlemin sonucu bekleniyor.";
            StaffUi.Note(this, "Bağlantı döndüğünde Bekleyen işlemi yinele düğmesini kullanın.");
        }
        catch { _retry = null; throw; }
        if (_retry is null)
        {
            await ReloadAsync();
            status.Text = "İşlem kaydedildi.";
        }
    }

    private sealed class View(GridControl grid, GridView rows, Func<string, Task<(Array, int)>> read,
        Action<FlowLayoutPanel> commands, bool low, bool paginated)
    {
        public GridControl Grid { get; } = grid;
        public Panel? Preview { get; set; }
        public GridView Rows { get; } = rows;
        public Func<string, Task<(Array, int)>> Read { get; } = read;
        public Action<FlowLayoutPanel> Commands { get; } = commands;
        public bool Low { get; } = low;
        public bool Paginated { get; } = paginated;
        public string? Sort { get; set; }
        public bool Desc { get; set; }
    }
}
