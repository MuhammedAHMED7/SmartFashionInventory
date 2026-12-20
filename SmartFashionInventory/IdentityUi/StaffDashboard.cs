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

internal sealed class StaffDashboard : CrimsonForm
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
    private WorkspaceHome? _home;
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
        _brand.Size = new Size(157, 35);
        _brand.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        _brand.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
        identity.Controls.Add(_brand);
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

        IconOnly(_collapse, "menu", "Menüyü daralt / genişlet (Ctrl+B)");
        IconOnly(_back, "back", "Önceki sayfa (Alt+Sol)");
        IconOnly(_mode, "moon", "Açık / koyu tema");
        DesktopLayout.BindThemeButton(_mode, this, _tips);
        CrimsonTheme.WithButton(_inbox, icon: "bell");
        _collapse.Click += (_, _) => { _preferredCompact = !_compact; UpdateRail(); };
        _back.Click += (_, _) => GoBack();
        _logout.Click += (_, _) => Close();
        _back.Enabled = false;
        _inbox.Enabled = false;
        _logout.Dock = DockStyle.Top;
        _logout.Margin = new Padding(0, 8, 0, 0);
        _rail.SizeChanged += (_, _) => SizeRailItems();
        _content.Resize += (_, _) => FitWorkspace();
        ClientSizeChanged += (_, _) => AdjustRail();
        DpiChanged += (_, _) => UpdateRail();
    }

    internal StaffDashboard(StaffApiClient client, StaffProfile profile, DesktopApiClient? connection = null) : this()
    {
        Text = RoleTitle(profile.Role.Code);
        var sites = profile.Locations.Select(x => x.Name).ToArray();
        var employee = new Label
        {
            Text = $"Çalışan: {profile.DisplayName}   ·   {profile.Role.Name}   ·   {(sites.Length == 0 ? "Konum atanmamış" : string.Join("  ·  ", sites))}",
            Dock = DockStyle.Fill, Height = 22, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Personel, rol ve çalışma konumu"
        };
        var account = StaffUi.Button("Hesap");
        CrimsonTheme.WithButton(account, icon: "staff");
        var menu = new ContextMenuStrip();
        if (profile.Role.Code != "manager") menu.Items.Add("Yönetim Devrini Kabul Et", null, async (_, _) => await AcceptTransferAsync(client));
        menu.Items.Add("Şifreyi Değiştir", null, async (_, _) => await ChangePasswordAsync(client));
        menu.Items.Add("Çıkış Yap", null, (_, _) => Close());
        account.Click += (_, _) =>
        {
            menu.BackColor = CrimsonTheme.Palette.Card;
            menu.ForeColor = CrimsonTheme.Palette.Text;
            menu.Show(account, new Point(0, account.Height));
        };
        Disposed += (_, _) => menu.Dispose();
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
        Add("Yapay Zekâ Asistanı", "assistant", () => new RetailAssistantForm(client, profile, openSizeGuide));
        var store = profile.Role.Code == "manager"
            ? Add("Mağaza Ayarları", "settings", () => new StoreSettingsForm(client)) : null;
        var checking = false;
        NoticeForm? noticeView = null;
        var notifications = Add("Bildirimler", "bell", () => noticeView = new NoticeForm(client, Refresh));
        Add("Ayarlar", "settings", () => new PersonalSettings(profile, () => ChangePasswordAsync(client), Close,
            read => { Navigate(notifications); noticeView?.SelectRead(read); },
            store == null ? null : () => Navigate(store),
            () => { _preferredCompact = DesktopAppearance.Current.Preferences.Compact; UpdateRail(); }));
        var shortcuts = Shortcuts(profile.Role.Code, _pages)
            .Select(page => (page.Title, page.Icon, (Action)(() => Navigate(page)))).ToList();
        if (profile.Role.Code == "salesperson")
        {
            shortcuts.Clear();
            if (cart != null) shortcuts.Add(("Yeni Satış", "sale", async () => await StartSale(null)));
            if (_pages.FirstOrDefault(p => p.Title == "Ürünler") is { } products)
                shortcuts.Add(("Ürün Ara", "catalog", () =>
                {
                    Navigate(products);
                    if (products.View is CatalogWorkspace catalog) catalog.FocusSearch();
                }));
            if (openSizeGuide != null) shortcuts.Add(("Beden Rehberi", "shirt", async () => await openSizeGuide()));
        }
        _home = new WorkspaceHome(client, profile, Text, shortcuts);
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
                _inbox.Text = count.Unread == 0 ? "Bildirimler" : $"Bildirimler ({count.Unread})";
                _inbox.AccessibleName = count.Unread == 0 ? "Bildirimler" : $"{count.Unread} okunmamış bildirim";
                DesktopLayout.Status(_online, "Çevrimiçi", Tone.Success);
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

    private TableLayoutPanel Header { get; }
    internal string ActivePage => _current?.Title ?? "";
    internal bool SidebarCollapsed => _compact;

    private bool FocusedOrChild() => ContainsFocus || ActiveForm == this;

    private void UpdateBrand()
    {
        _brand.Text = DesktopAppearance.Current.StoreName;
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
        var button = StaffUi.Button(title);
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
        }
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
        _current = page;
        _pageTitle.Text = page.Title;
        _pageTitle.AccessibleName = page.Title;
        AccessibleDescription = page.Title;
        CrimsonTheme.Select(page.Button, true);
        _back.Enabled = _history.Count > 0;
        page.View.Show();
        page.View.BringToFront();
        FitWorkspace();
        if (page.View is WorkspaceHome home) _ = home.LoadAsync();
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
        _brand.Visible = !_compact;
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
        var count = Math.Max(1, _rail.Controls.Count);
        var height = Math.Clamp(_rail.ClientSize.Height / count - 3, CrimsonTheme.Pixels(this, 32), CrimsonTheme.Pixels(this, 40));
        foreach (var button in _rail.Controls.OfType<SimpleButton>())
        {
            button.Height = height;
            var permitted = CrimsonTheme.Pixels(this, (_compact ? CrimsonTheme.CompactSidebarWidth : CrimsonTheme.SidebarWidth) - 19);
            button.Width = Math.Max(28, Math.Min(permitted, _rail.ClientSize.Width) - (_rail.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0));
            button.Appearance.TextOptions.HAlignment = _compact ? DevExpress.Utils.HorzAlignment.Center : DevExpress.Utils.HorzAlignment.Near;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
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
        return titles.SelectMany(title => pages.Where(page => page.Title == title)).ToArray();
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
