using System.Net.Http;
using DevExpress.XtraBars.Alerter;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.InventoryUi;
using SmartFashionInventory.OperationsUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.PurchaseUi;
using SmartFashionInventory.SalesUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

namespace SmartFashionInventory.IdentityUi;

internal sealed partial class StaffDashboard : CrimsonForm
{
    private readonly TableLayoutPanel _shell = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
    private readonly FlowLayoutPanel _rail = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly LabelControl _pageTitle = CrimsonTheme.Label("Ana Sayfa", CrimsonTheme.Section);
    private readonly LabelControl _brand = CrimsonTheme.Label(DesktopPreferences.ApplicationName, CrimsonTheme.Strong);
    private readonly BrandMark _mark = new(34, CrimsonTheme.Champagne);
    private readonly LabelControl _online = CrimsonTheme.Label("", CrimsonTheme.Caption);
    private readonly ToolTip _tips = new() { ShowAlways = true };
    private readonly AlertControl _alerts = new() { AutoFormDelay = 4500 };
    private readonly SimpleButton _collapse = StaffUi.Button("Menüyü Daralt");
    private readonly SimpleButton _back = StaffUi.Button("Geri");
    private readonly SimpleButton _mode = StaffUi.Button("Koyu Tema");
    private readonly SimpleButton _inbox = StaffUi.Button("Bildirimler");
    private readonly SimpleButton _logout = StaffUi.Button("Çıkış Yap");
    private readonly List<Page> _pages = [];
    private readonly Stack<Page> _history = new();
    private readonly CancellationTokenSource _lifetime = new();
    private Page? _current;
    private Panel? _home;
    private bool _seller;
    private TextEdit? _quickSearch;
    private readonly Panel _connection = new() { Dock = DockStyle.Top, Height = 33, Margin = Padding.Empty };

    private bool _compact;
    private bool? _preferredCompact = DesktopAppearance.Current.Preferences.Compact;
    private bool _closed;

    public StaffDashboard()
    {
        Text = "Personel Paneli";
        ClientSize = new Size(1320, 790);
        MinimumSize = new Size(780, 500);
        StartPosition = FormStartPosition.CenterScreen;
        _shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, CrimsonTheme.SidebarWidth));
        _shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(_shell);
        var sidebar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty, Padding = new Padding(9) };
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        CrimsonTheme.WithSurface(sidebar, Surface.Sidebar);
        var identity = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 10, 0, 16) };
        identity.Controls.Add(_mark);
        _brand.AutoSizeMode = LabelAutoSizeMode.None;
        _brand.Size = new Size(164, 36);
        _brand.Appearance.Font = CrimsonTheme.Brand;
        _brand.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        _brand.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
        var brandBlock=new Panel { Size=new Size(166,54), Margin=Padding.Empty };
        _brand.Location=Point.Empty;
        var signature=CrimsonTheme.Label("S M A R T   I N V E N T O R Y",Studio.Micro,true);
        signature.Location=new Point(3,36);
        signature.AutoSizeMode=LabelAutoSizeMode.Default;
        brandBlock.Controls.AddRange([_brand,signature]);
        identity.Controls.Add(brandBlock);
        sidebar.Controls.Add(identity, 0, 0);
        sidebar.Controls.Add(_rail, 0, 1);
        sidebar.Controls.Add(_logout, 0, 2);
        _shell.Controls.Add(sidebar, 0, 0);

        var work = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        work.RowStyles.Add(new RowStyle(SizeType.Absolute, CrimsonTheme.Pixels(this, 94)));
        work.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        work.Controls.Add(_content, 0, 1);
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = false, ColumnCount = 2, RowCount = 2,
            Padding = new Padding(16, 8, 12, 8), Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.RowStyles.Add(new RowStyle(SizeType.Absolute, CrimsonTheme.Pixels(this, 30)));
        CrimsonTheme.WithCard(header);
        var leading = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty };
        _pageTitle.AutoSizeMode = LabelAutoSizeMode.Default;
        _pageTitle.Margin = new Padding(10, 8, 8, 2);
        leading.Controls.AddRange([_collapse, _back, _pageTitle]);
        header.Controls.Add(leading, 0, 0);
        var controls = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        controls.Controls.AddRange([_mode, _inbox]);
        header.Controls.Add(controls, 1, 0);
        _online.AutoSizeMode = LabelAutoSizeMode.Default;
        header.Controls.Add(_online, 1, 1);
        work.Controls.Add(header, 0, 0);
        _shell.Controls.Add(work, 1, 0);
        Header = header;
        TitleStrip(work);

        IconOnly(_collapse, "menu", "Menüyü daralt / genişlet (Ctrl+B)");
        IconOnly(_back, "back", "Önceki sayfa (Alt+Sol)");
        IconOnly(_mode, "moon", "Açık / koyu tema");
        DesktopLayout.BindThemeButton(_mode, this, _tips);
        CrimsonTheme.WithButton(_inbox, icon: "bell");
        _collapse.Click += (_, _) => { _preferredCompact = !_compact; UpdateRail(); };
        _back.Click += (_, _) => GoBack();
        _logout.Click += (_, _) => RequestLogout();
        _back.Enabled = false;
        _inbox.Enabled = false;
        _logout.Dock = DockStyle.Top;
        _logout.Margin = new Padding(0, 8, 0, 0);
        _rail.Margin=Padding.Empty;
        _rail.SizeChanged += (_, _) => SizeRailItems();
        _content.Resize += (_, _) => FitWorkspace();
        ClientSizeChanged += (_, _) => AdjustRail();
        DpiChanged += (_, _) => UpdateRail();
    }

    internal StaffDashboard(StaffApiClient client, StaffProfile profile, DesktopApiClient? connection = null) : this()
    {
        Text = Program.WindowTitle(RoleTitle(profile.Role.Code));
        _metricsClient=client;
        _seller = profile.Role.Code == "salesperson";
        var sites = profile.Locations.Select(x => x.Name).ToArray();
        var employee = new Label
        {
            Text = $"Çalışan: {profile.DisplayName}   ·   {profile.Role.Name}   ·   {(sites.Length == 0 ? "Konum atanmamış" : string.Join("  ·  ", sites))}",
            Dock = DockStyle.Fill, Height = 22, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Personel, rol ve çalışma konumu"
        };
        _scope=string.Join("  ·  ",sites);
        var account = StaffUi.Button("Hesap");
        CrimsonTheme.WithButton(account, icon: "staff");

        ((FlowLayoutPanel)Header.GetControlFromPosition(1, 0)!).Controls.Add(account);
        Header.Controls.Add(employee, 0, 1);
        _tips.SetToolTip(employee, employee.Text);

        bool Has(params string[] permissions) => profile.Permissions.Any(p => permissions.Contains(p));
        var home = Add("Ana Sayfa", "home", () => _home!);
        Page? sales = null;
        async Task StartSale(SizeGuideSelection? selection)
        {
            if (sales == null) return;
            Navigate(sales);
            if (sales.View is SalesWorkspace workspace) await workspace.StartSaleAsync(selection);
        }
        Func<SizeGuideSelection?, Task>? cart = Has(SalesPermissions.Sell) ? StartSale : null;
        if (Has(InventoryPermissions.CatalogRead))
            Add("Ürünler", "catalog", () => new CatalogWorkspace(client, profile, cart: cart));
        if (Has(InventoryPermissions.InventoryRead))
            Add("Stok Yönetimi", "stock", () => new CatalogWorkspace(client, profile, stockFirst: true, cart: cart));
        if (Has(TransferPermissions.Request, TransferPermissions.Warehouse, TransferPermissions.Review))
            Add("Stok Talepleri", "transfer", () => new StockRequestsForm(client, profile));
        if (Has(PurchasePermissions.Manage, PurchasePermissions.Review, PurchasePermissions.Receive, PurchasePermissions.Decide))
            Add("Satın Alma", "purchase", () => new PurchaseWorkspace(client, profile));
        if (Has(PurchasePermissions.Manage))
            Add("Tedarikçiler", "purchase", () => new PurchaseWorkspace(client, profile, suppliersFirst: true));
        if (Has(SalesPermissions.Sell, SalesPermissions.Checkout, SalesPermissions.Review, SalesPermissions.DecideReturn))
            sales = Add(Has(SalesPermissions.Checkout) ? "Kasa" : "Satışlar", "sale", () => new SalesWorkspace(client, profile));
        if (!Has(SalesPermissions.Sell) && Has(SalesPermissions.Checkout, SalesPermissions.Review, SalesPermissions.DecideReturn))
            Add("İade İşlemleri", "back", () => new SalesWorkspace(client, profile, returnsFirst: true));
        if (Has(StaffPermissions.Review, StaffPermissions.Employees, StaffPermissions.History, StaffPermissions.Delegate))
            Add("Çalışanlar", "staff", () => new StaffManagementForm(client, profile));
        if (profile.Role.Code == "manager")
            Add("Onay Merkezi", "approval", () => new ApprovalCenter(client));
        Add("Raporlar", "reports", () => new ReportForm(client));
        Func<Task>? openSizeGuide = AssistantCapabilities.CanUseSizeGuide(profile) && sales is { } sellerPage
            ? async () =>
            {
                Navigate(sellerPage);
                if (sellerPage.View is SalesWorkspace workspace) await workspace.OpenSizeGuideAsync();
            } : null;
        var assistant = Add("Yapay Zekâ Asistanı", "assistant", () => new RetailAssistantForm(client, profile, openSizeGuide));
        var store = profile.Role.Code == "manager"
            ? Add("Mağaza Ayarları", "settings", () => new StoreSettingsForm(client)) : null;
        var checking = false;
        NoticeForm? noticeView = null;
        var notifications = Add("Bildirimler", "bell", () => noticeView = new NoticeForm(client, Refresh));
        var settings=Add("Ayarlar", "settings", () => new PersonalSettings(profile, () => ChangePasswordAsync(client), RequestLogout,
            read => { Navigate(notifications); noticeView?.SelectRead(read); },
            store == null ? null : () => Navigate(store),
            () => { _preferredCompact = DesktopAppearance.Current.Preferences.Compact; UpdateRail(); }));
        GroupRail();
        var personal = new Page("Hesap","staff",account,()=>Account(profile,async ()=>await ChangePasswordAsync(client),
            async ()=>{
                if(profile.Role.Code!="manager") await AcceptTransferAsync(client);
                else if(_pages.FirstOrDefault(p=>p.Title=="Çalışanlar") is { } staff) Navigate(staff);
            },()=>Navigate(settings)));
        account.Click+=(_,_)=>Navigate(personal);
        if (_seller && sales != null &&
            _pages.FirstOrDefault(p => p.Title == "Ürünler") is { } products &&
            _pages.FirstOrDefault(p => p.Title == "Stok Yönetimi") is { } stock)
        {
            void Search(string term)
            {
                Navigate(products);
                ((CatalogWorkspace)products.View!).FindProducts(term, false);
            }
            void LowStock()
            {
                Navigate(stock);
                ((CatalogWorkspace)stock.View!).FindProducts("", true);
            }
            void Queue()
            {
                Navigate(sales);
                ((SalesWorkspace)sales.View!).ShowQueue();
            }
            async Task Detail(int id, int? location)
            {
                Prepare(products);
                await ((CatalogWorkspace)products.View!).ShowProductAsync(id, location);
            }

            ConfigureSalesHeader(profile, employee, account, Search);
            _home = new SalesHome(client, profile, cart == null ? null : () => StartSale(null), openSizeGuide,
                LowStock, Queue, Detail, () => Navigate(assistant), () => Navigate(notifications));
        }
        else
        {
            if(_pages.FirstOrDefault(p=>p.Title=="Ürünler") is { } catalogPage)
                ConfigureSalesHeader(profile,employee,account,term=>{
                    Navigate(catalogPage);
                    ((CatalogWorkspace)catalogPage.View!).FindProducts(term,false);
                });
            var shortcuts = Shortcuts(profile.Role.Code, _pages)
                .Select(page => (page.Title, page.Icon, (Action)(() => Navigate(page))));
            _home = new WorkspaceHome(client, profile, Text, shortcuts);
        }
        var productPage=_pages.FirstOrDefault(p=>p.Title=="Ürünler");
        void OpenCollection(int? category)
        {
            if (productPage==null) return;
            Navigate(productPage);
            ((CatalogWorkspace)productPage.View!).FindProducts("",false,category);
        }
        async Task ShowFeatured(int productId)
        {
            if (productPage==null) return;
            Prepare(productPage);
            await ((CatalogWorkspace)productPage.View!).ShowProductAsync(productId,null);
        }
        _home = new HomeHub(_home,client,profile,OpenCollection,ShowFeatured,()=>Navigate(assistant),()=>Navigate(notifications));
        _inbox.Enabled = true;
        _inbox.Click += (_, _) => Navigate(notifications);
        var appearance = DesktopAppearance.Current;
        appearance.BrandingChanged += UpdateBrand;
        Disposed += (_, _) => appearance.BrandingChanged -= UpdateBrand;
        UpdateBrand();

        RealtimeNotices? live = null;
        void Refresh() => OnUi(async () =>
        {
            if (checking) return;
            checking = true;
            try
            {
                if (connection is not null && await connection.CheckAsync(_lifetime.Token) != ServerConnectionStatus.Ready)
                {
                    if (!IsDisposed) DesktopLayout.Status(_online, "Bağlantı kesildi", Tone.Warning);
                    return;
                }
                var count = await client.GetAsync<NoticeCount>("/notifications/count");
                if (IsDisposed) return;
                _inbox.Text = _quickSearch != null ? (count.Unread == 0 ? "" : count.Unread.ToString()) : count.Unread == 0 ? "Bildirimler" : $"Bildirimler ({count.Unread})";
                if (_quickSearch != null) CrimsonTheme.WithButton(_inbox, icon: "bell");
                _inbox.AccessibleName = count.Unread == 0 ? "Bildirimler" : $"{count.Unread} okunmamış bildirim";
                _tips.SetToolTip(_inbox, _inbox.AccessibleName);
                DesktopLayout.Status(_online, _quickSearch != null ? "●  Çevrimiçi" : "Çevrimiçi", Tone.Success);
                if (noticeView is { Visible: true } inbox) inbox.RefreshFromSignal();
            }
            catch (StaffApiException ex)
            {
                if (!IsDisposed) DesktopLayout.Status(_online, ex.Status == System.Net.HttpStatusCode.Unauthorized
                    ? "Oturum doğrulanamadı" : "Mağazaya ulaşılamıyor", Tone.Warning);
            }
            catch (OperationCanceledException) when (_closed) { }
            catch (Exception) { if (!IsDisposed) DesktopLayout.Status(_online, "Mağazaya ulaşılamıyor", Tone.Warning); }
            finally { checking = false; }
        });
        void Arrived(int id) => OnUi(async () =>
        {
            try
            {
                var row = await client.GetAsync<NoticeDocument>($"/notifications/{id}/target");
                if (appearance.Preferences.Toasts && !IsDisposed && Visible && FocusedOrChild() && _current != notifications)
                    _alerts.Show(this, "Bildirimler", row.Title);
            }
            catch (Exception) { }
        });
        Shown += (_, _) =>
        {
            var available = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, available.Width - 16), Math.Min(MinimumSize.Height, available.Height - 16));
            Size = new Size(Math.Min(Width, available.Width - 12), Math.Min(Height, available.Height - 12));
            if (_current is null) Navigate(home);
            UpdateRail();
            Refresh();
            live = new RealtimeNotices(client, Refresh, Arrived);
            live.Start();
        };
        FormClosed += async (_, _) =>
        {
            _closed = true;
            await _lifetime.CancelAsync();
            if (live is not null) await live.DisposeAsync();
        };
    }

    private void ConfigureSalesHeader(StaffProfile profile, Label employee, SimpleButton account, Action<string> search)
    {
        var work = (TableLayoutPanel)Header.Parent!;
        work.RowStyles[0].Height = CrimsonTheme.Pixels(this, 60);
        Header.RowStyles[1].Height = 0;
        employee.Visible = false;
        _brand.Appearance.Font = CrimsonTheme.Brand;
        var sidebar = (TableLayoutPanel)_rail.Parent!;
        sidebar.RowCount = 4;
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sidebar.SetRow(_logout, 3);
        _online.AutoSizeMode = LabelAutoSizeMode.None;
        _online.Size = new Size(189, 24);
        _online.Margin = Padding.Empty;
        _online.Location = new Point(8, 7);
        _connection.Controls.Add(_online);
        sidebar.RowStyles[2] = new RowStyle(SizeType.Absolute, 35);
        sidebar.Controls.Add(_connection, 0, 2);
        var controls = Header.GetControlFromPosition(1, 0)!;
        Header.ColumnCount = 3;
        Header.ColumnStyles[0].Width = 38;
        Header.ColumnStyles.Insert(1, new ColumnStyle(SizeType.Percent, 62));
        Header.SetColumn(controls, 2);
        var leading = (FlowLayoutPanel)Header.GetControlFromPosition(0, 0)!;
        leading.WrapContents = false;
        account.Text = string.Concat(profile.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(n => n[..1])).ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
        _tips.SetToolTip(account, employee.Text);
        var initials=account.Text;
        void AccountLabel(){
            account.Text=ClientSize.Width>CrimsonTheme.Pixels(this,1250) && profile.DisplayName.Length<=24 ? initials+"   "+profile.DisplayName+"  ▾" : initials;
            account.AutoSize=false;
            account.Size=new Size(TextRenderer.MeasureText(account.Text, CrimsonTheme.Strong).Width+CrimsonTheme.Pixels(this,22), CrimsonTheme.Pixels(this,38));
        }
        ClientSizeChanged+=(_,_)=>AccountLabel();
        AccountLabel();
        account.MinimumSize = new Size(50, 38);
        _inbox.MinimumSize = new Size(64, 38);
        _inbox.Text = "";
        foreach (var button in new[] { _mode, _inbox, account, _back, _collapse })
            button.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        account.ImageOptions.SvgImage = null;
        CrimsonTheme.WithButton(account);
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1,
            Padding = new Padding(6,0,4,0), Margin = new Padding(6, 2, 32, 4) };
        Studio.Corners(bar,10);
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 35));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54));
        CrimsonTheme.WithSurface(bar, Surface.Raised);
        _quickSearch = new TextEdit { AccessibleName = "Genel ürün araması", Anchor = AnchorStyles.Left | AnchorStyles.Right };
        _quickSearch.Properties.NullValuePrompt = "Ürün adı, SKU veya barkod ara";
        _quickSearch.Properties.MaxLength = 100;
        _quickSearch.Properties.Appearance.Font = CrimsonTheme.Body;
        _quickSearch.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        void Submit()
        {
            var query = _quickSearch.Text.Trim();
            _quickSearch.Text = "";
            search(query);
        }
        _quickSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submit(); }
            if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; _quickSearch.Text = ""; }
        };
        var submit = new HomeAction("Ürün Ara", "search", iconOnly: true);
        submit.AutoSize = false;
        submit.MinimumSize = Size.Empty;
        submit.Dock = DockStyle.Fill;
        submit.Margin = Padding.Empty;
        submit.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        submit.Click += (_, _) => Submit();
        _tips.SetToolTip(submit, "Ürün Ara (Enter)");
        var hint = CrimsonTheme.Label("Ctrl K", CrimsonTheme.Caption, true);
        hint.Anchor = AnchorStyles.None;
        hint.AutoSizeMode = LabelAutoSizeMode.Default;
        bar.Controls.Add(submit, 0, 0);
        bar.Controls.Add(_quickSearch, 1, 0);
        bar.Controls.Add(hint, 2, 0);
        Header.Controls.Add(bar, 1, 0);
    }

    private TableLayoutPanel Header { get; }
    internal string ActivePage => _current?.Title ?? "";
    internal bool SidebarCollapsed => _compact;

    private bool FocusedOrChild() => ContainsFocus || ActiveForm == this;

    private void UpdateBrand()
    {
        _brand.Text = DesktopAppearance.Current.StoreName;
        _brand.Appearance.Font = _brand.Text.Length > 11 ? CrimsonTheme.Strong : CrimsonTheme.Brand;
        _tips.SetToolTip(_brand, _brand.Text);
        _mark.Reload();
    }

    private Page Add(string title, string icon, Func<Control> create)
    {
        var button = RailButton(title, icon);
        var page = new Page(title, icon, button, create);
        _pages.Add(page);
        button.Click += (_, _) => Navigate(page);
        return page;
    }

    private SimpleButton RailButton(string title, string icon)
    {
        var button = new HomeNavigation(title, title switch
        {
            "Ürünler" => "shirt", "Satışlar" => "purchase", "Yapay Zekâ Asistanı" => "sparkle", _ => icon
        });
        button.Tag = title;
        button.AutoSize = false;
        button.MinimumSize = Size.Empty;
        button.Height = CrimsonTheme.ActionHeight;
        button.Margin = new Padding(0, 0, 0, 3);
        button.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
        CrimsonTheme.WithButton(button, icon: icon, rail: true);
        _tips.SetToolTip(button, title);
        _rail.Controls.Add(button);
        return button;
    }

    private void Navigate(Page page, bool remember = true)
    {
        if (_current == page) return;
        if (_current is { } old)
        {
            if (remember) _history.Push(old);
            if (old.View is not null) old.View.Hide();
            CrimsonTheme.Select(old.Button, false);
            if (old.Button is HomeNavigation previous) previous.SetActive(false);
        }
        Prepare(page);
        ShowPage(page);
    }

    private void Prepare(Page page)
    {
        if (page.View is null || page.View.IsDisposed)
        {
            page.View = page.Create();
            if (page.View is Form form)
            {
                form.TopLevel = false;
                form.FormBorderStyle = FormBorderStyle.None;
                form.MinimumSize = Size.Empty;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
            }
            page.View.Dock = DockStyle.Fill;
            _content.Controls.Add(page.View);
        }
    }

    private void ShowPage(Page page)
    {
        _current = page;
        _ = LoadRibbonAsync(page);
        _titleSize?.Invoke();
        _pageTitle.Appearance.Font=CrimsonTheme.Strong;
        _pageTitle.Text = (_quickSearch!=null && ClientSize.Width>CrimsonTheme.Pixels(this,1190) ? "Fashion   ›   " : "")+page.Title;
        _pageTitle.AccessibleName = page.Title;
        AccessibleDescription = page.Title;
        CrimsonTheme.Select(page.Button, true);
        if (page.Button is HomeNavigation active) active.SetActive(true);
        _back.Enabled = _history.Count > 0;
        if (_quickSearch != null) _back.Visible = page.View != _home && _back.Enabled;
        page.View!.Show();
        page.View.BringToFront();
        FitWorkspace();
        if (page.View is HomeHub hub) _ = hub.RefreshPageAsync();
        if (page.View is NoticeForm notices) notices.RefreshFromSignal();
    }

    private void GoBack()
    {
        if (_history.TryPop(out var previous)) Navigate(previous, remember: false);
    }

    private void AdjustRail()
    {
        if (_compact != ShouldCollapse()) UpdateRail();
    }

    private bool ShouldCollapse() => ClientSize.Width < CrimsonTheme.Pixels(this, 990) || _preferredCompact == true;

    private void UpdateRail()
    {
        _compact = ShouldCollapse();
        _shell.ColumnStyles[0].Width = CrimsonTheme.Pixels(this, _compact ? CrimsonTheme.CompactSidebarWidth : CrimsonTheme.SidebarWidth);
        _brand.Parent!.Visible = !_compact;
        if (_quickSearch != null) _connection.Visible = !_compact;
        var canExpand = ClientSize.Width >= CrimsonTheme.Pixels(this, 990);
        _collapse.Enabled = canExpand;
        _collapse.AccessibleName = !canExpand ? "Menü küçük pencerede daraltıldı" : _compact ? "Menüyü genişlet" : "Menüyü daralt";
        _tips.SetToolTip(_collapse, _collapse.AccessibleName + (canExpand ? " (Ctrl+B)" : ""));
        _logout.Text = _compact ? "" : "Çıkış Yap";
        CrimsonTheme.WithButton(_logout, icon: "logout", rail: true);
        _logout.MinimumSize = Size.Empty;
        _logout.AutoSize = false;
        _logout.Height = CrimsonTheme.Pixels(this, CrimsonTheme.ActionHeight);
        foreach (var button in _rail.Controls.OfType<SimpleButton>())
        {
            button.Text = _compact ? "" : button.Tag?.ToString();
            CrimsonTheme.Refresh(button);
        }
        SizeRailItems();
    }

    private void FitWorkspace()
    {
        if (_current?.View is Form { IsDisposed: false } form && _content.ClientSize.Width > 0)
            form.Bounds = _content.ClientRectangle;
    }

    private void SizeRailItems()
    {
        var count = Math.Max(1,_pages.Count);
        var labels = _rail.Controls.OfType<LabelControl>().ToArray();
        var grouped=!_compact && _rail.ClientSize.Height>=CrimsonTheme.Pixels(this,count*35+labels.Length*29);
        foreach(var label in labels) label.Visible=grouped;
        var used=grouped ? labels.Sum(l=>l.Height+l.Margin.Vertical):0;
        var height = Math.Clamp((_rail.ClientSize.Height-used) / count - 3, CrimsonTheme.Pixels(this, 32), CrimsonTheme.Pixels(this, 40));
        foreach (var button in _rail.Controls.OfType<SimpleButton>())
        {
            button.Height = height;
            var permitted = CrimsonTheme.Pixels(this, (_compact ? CrimsonTheme.CompactSidebarWidth : CrimsonTheme.SidebarWidth) - 22);
            button.Width = Math.Max(28, Math.Min(permitted, _rail.ClientSize.Width-2));
            button.Appearance.TextOptions.HAlignment = _compact ? DevExpress.Utils.HorzAlignment.Center : DevExpress.Utils.HorzAlignment.Near;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F5 && _current?.View is HomeHub hub) { _ = hub.RefreshPageAsync(); return true; }
        if (keyData == (Keys.Control | Keys.K) && _quickSearch is { CanFocus: true })
        {
            _quickSearch.Focus();
            _quickSearch.SelectAll();
            return true;
        }
        if (keyData == (Keys.Control | Keys.B)) { _collapse.PerformClick(); return true; }
        if (keyData == (Keys.Alt | Keys.Left) && _back.Enabled) { GoBack(); return true; }
        if (keyData == Keys.F6 && _current?.View is { } view) return view.SelectNextControl(null, true, true, true, true);
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void IconOnly(SimpleButton button, string icon, string description)
    {
        button.MinimumSize = new Size(CrimsonTheme.ActionHeight, CrimsonTheme.ActionHeight);
        button.AutoSize = false;
        button.Size = button.MinimumSize;
        button.Text = "";
        button.AccessibleName = description;
        CrimsonTheme.WithButton(button, icon: icon);
        _tips.SetToolTip(button, description);
    }

    private void OnUi(Func<Task> action)
    {
        if (_closed || IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke((Action)(async () => { if (!_closed && !IsDisposed) await action(); })); }
        catch (InvalidOperationException) when (_closed || IsDisposed || !IsHandleCreated) { }
    }

    private static Page[] Shortcuts(string role, List<Page> pages)
    {
        string[] titles = role switch
        {
            "manager" => ["Çalışanlar", "Raporlar", "Stok Yönetimi", "Satın Alma"],
            "assistant-manager" => ["Çalışanlar", "Stok Talepleri", "Satın Alma", "Raporlar"],
            "department-supervisor" => ["Stok Yönetimi", "Stok Talepleri", "Ürünler"],
            "salesperson" => ["Satışlar", "Ürünler", "Stok Yönetimi"],
            "cashier" => ["Kasa", "İade İşlemleri", "Bildirimler"],
            "warehouse-supervisor" => ["Stok Talepleri", "Satın Alma", "Stok Yönetimi"],
            _ => ["Satın Alma", "Tedarikçiler", "Bildirimler"]
        };
        return titles.Append("Yapay Zekâ Asistanı").SelectMany(title => pages.Where(page => page.Title == title)).ToArray();
    }

    private static string RoleTitle(string role) => role switch
    {
        "manager" => "Yönetim Paneli",
        "assistant-manager" => "Yönetici Yardımcısı Paneli",
        "department-supervisor" => "Reyon Paneli",
        "salesperson" => "Satış Danışmanı Paneli",
        "cashier" => "Kasa Paneli",
        "warehouse-supervisor" => "Depo Paneli",
        "purchasing-officer" => "Satın Alma Paneli",
        _ => "Personel Paneli"
    };

    private async Task AcceptTransferAsync(StaffApiClient client)
    {
        using var editor = new StaffEditor("Yönetim Devrini Kabul Et");
        var code = StaffUi.Field(editor.Fields, "Tek kullanımlık devir kodu", password: true, max: 64);
        var password = StaffUi.Field(editor.Fields, "Geçerli şifre", password: true, max: 128);
        if (!editor.Confirm(this)) return;
        try
        {
            var recovery = await client.PostAsync<ManagerRecovery>("/staff/authority/acceptance",
                new AcceptManagerTransfer(code.Text.Trim(), password.Text));
            ShowCode(this, "Yeni Kurtarma Kodu", recovery.Code, recovery.ExpiresAt);
            client.ForgetSession();
            Close();
        }
        catch (Exception error) { StaffUi.Error(this, error); }
    }

    private async Task ChangePasswordAsync(StaffApiClient client)
    {
        using var editor = new StaffEditor("Şifreyi Değiştir");
        var current = StaffUi.Field(editor.Fields, "Geçerli şifre", password: true, max: 128);
        var next = StaffUi.Field(editor.Fields, "Yeni şifre", password: true, max: 128);
        var repeat = StaffUi.Field(editor.Fields, "Şifre Tekrarı", password: true, max: 128);
        if (!editor.Confirm(this)) return;
        try
        {
            await client.SendAsync(HttpMethod.Post, "/auth/password", new ChangeStaffPassword(current.Text, next.Text, repeat.Text));
            client.ForgetSession();
            StaffUi.Note(this, "Şifreniz değiştirildi. Yeniden giriş yapın.");
            Close();
        }
        catch (Exception error) { StaffUi.Error(this, error); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_lifetimeDisposed)
        {
            _lifetimeDisposed = true;
            _lifetime.Dispose();
            _alerts.Dispose();
            _tips.Dispose();
        }
        base.Dispose(disposing);
    }

    private bool _lifetimeDisposed;

    private sealed record Page(string Title, string Icon, SimpleButton Button, Func<Control> Create)
    {
        internal Control? View { get; set; }
    }


    internal static void ShowCode(IWin32Window owner, string title, string value, DateTimeOffset expiry)
    {
        using var editor = new StaffEditor(title);
        var code = StaffUi.Field(editor.Fields, title, max: 100);
        code.Text = value;
        code.Properties.ReadOnly = true;
        editor.Fields.Add(new LabelControl { Text = $"Son kullanım: {expiry.ToLocalTime():g}. Kodu güvenli olarak saklayın." });
        editor.Confirm(owner);
        code.Text = string.Empty;
    }
}

internal sealed class StaffEditor : CrimsonForm
{
    public StaffEditor(string title)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(570, 460);
        var sheet = new Panel { Dock = DockStyle.Fill };
        Controls.Add(sheet);
        CrimsonTheme.WithCard(sheet);
        Fields = StaffUi.Layout(sheet);
        StaffUi.Heading(Fields, title);
        Fields.Add(DesktopLayout.Rule());
    }

    public TableLayoutPanel Fields { get; }

    public bool Confirm(IWin32Window owner)
    {
        var actions = StaffUi.Actions(Fields);
        var ok = StaffUi.Button("Tamam", primary: true);
        ok.DialogResult = DialogResult.OK;
        var cancel = StaffUi.Button("Vazgeç");
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(ok);
        actions.Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
        return ShowDialog(owner) == DialogResult.OK;
    }
}
