using System.Net;
using System.Net.Http;
using DevExpress.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.PurchaseUi;

internal sealed partial class PurchaseWorkspace : CrimsonForm
{
    internal const string OrdersPath = "/purchase-orders";
    internal const string SuppliersPath = "/suppliers";
    private readonly StaffApiClient? _client;
    private readonly GridView _rows = new();
    private readonly ComboBoxEdit _mode = StockRequestsForm.Choice("Satın alma görünümü");
    private readonly ComboBoxEdit _state = StockRequestsForm.Choice("Durum filtresi");
    private readonly TextEdit _search = new() { AccessibleName = "Ara", Width = 185 };
    private bool _canManage;
    private bool _busy;
    private int _page = 1;
    private int _total;
    private int? _supplierId;
    private int _supplierMode;
    private string? _sort;
    private bool _desc;
    private (HttpMethod Method, string Path, object Body, Guid Key)? _pending;
    private SimpleButton? _retry;

    public PurchaseWorkspace()
    {
        InitializeComponent();
        DesktopLayout.StyleToolbar(filters);
    }

    internal PurchaseWorkspace(StaffApiClient client, StaffProfile profile, bool suppliersFirst = false) : this()
    {
        _client = client;
        _canManage = profile.Permissions.Contains(PurchasePermissions.Manage);
        var modes = new List<string> { "Satın Alma Siparişleri", "Onay Bekleyen Siparişler", "Bekleyen Teslimatlar",
            "Teslimat Geçmişi", "Satın Alma Geçmişi" };
        _supplierMode = -1;
        if (_canManage)
        {
            _supplierMode = modes.Count;
            modes.Add("Tedarikçiler");
        }
        StaffUi.Fill(_mode, modes);
        _mode.SelectedIndex = suppliersFirst && _canManage ? _supplierMode : 0;
        _search.Properties.NullValuePrompt = "Sipariş, firma veya SKU";
        filters.Controls.AddRange([_mode, _state, _search]);
        CrimsonTheme.WithButton(AddButton(filters, "Ara / Filtrele", async () => { _page = 1; await LoadAsync(); }), icon: "search");
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await RunAsync(async () => { _page = 1; await LoadAsync(); });
        };
        grid.MainView = _rows;
        grid.ViewCollection.Add(_rows);
        _rows.OptionsBehavior.Editable = false;
        _rows.OptionsView.ShowGroupPanel = false;
        _rows.OptionsView.ColumnAutoWidth = false;
        _rows.EndSorting += async (_, _) =>
        {
            if (_busy || _rows.SortInfo.Count == 0) return;
            var sort = _rows.SortInfo[0];
            _sort = sort.Column.Tag as string;
            _desc = sort.SortOrder == ColumnSortOrder.Descending;
            await RunAsync(async () => { _page = 1; await LoadAsync(); });
        };
        _mode.SelectedIndexChanged += async (_, _) => await RunAsync(async () =>
        {
            _supplierId = null;
            ConfigureMode();
            await LoadAsync();
        });
        Studio.Pair(layout,grid,1,Studio.Inspector(grid,_rows,"Seçili kayıt", "purchase",async()=>await RunAsync(OpenDetailsAsync)));
        _rows.DoubleClick += async (_, _) => await RunAsync(OpenDetailsAsync);
        Shown += async (_, _) => await RunAsync(async () => { ConfigureMode(); await LoadAsync(); });
    }

    private bool Suppliers => _mode.SelectedIndex == _supplierMode;
    private StaffApiClient Client => _client ?? throw new InvalidOperationException("Sunucu istemcisi tanımlı değil.");

    private void ConfigureMode()
    {
        _page = 1;
        _sort = null;
        _desc = false;
        _rows.Columns.Clear();
        foreach (Control child in buttons.Controls.Cast<Control>().ToArray()) child.Dispose();
        if (Suppliers)
        {
            StaffUi.Fill(_state, ["Tüm tedarikçiler", "Aktif", "Pasif"]);
            Columns(("Code", "Tedarikçi Kodu", "code"), ("Company", "Firma Adı", "company"), ("Contact", "Yetkili Kişi", null),
                ("Phone", "Telefon", null), ("Email", "E-posta", null), ("Status", "Durum", null));
            AddButton(buttons, "Tedarikçi Ekle", () => EditSupplierAsync(null));
            AddButton(buttons, "Tedarikçi Düzenle", async () =>
            {
                if (_rows.GetFocusedRow() is SupplierView view) await EditSupplierAsync(view.Id);
            });
            AddButton(buttons, "Satın Alma Geçmişi", async () =>
            {
                if (_rows.GetFocusedRow() is not SupplierView view) return;
                _mode.SelectedIndex = 4;
                _supplierId = view.Id;
                ConfigureMode();
                await LoadAsync();
            });
        }
        else
        {
            StaffUi.Fill(_state, new[] { "Tüm durumlar" }.Concat(Enum.GetValues<PurchaseStatus>().Select(State)));
            Columns(("Number", "Sipariş Numarası", "number"), ("Supplier", "Tedarikçi", "supplier"),
                ("Warehouse", "Teslimat Konumu", null), ("Date", "Sipariş Tarihi", "date"), ("Expected", "Tahmini Teslimat", null),
                ("Status", "Durum", null), ("Total", "Toplam (TL)", "total"), ("Remaining", "Kalan", null));
            if (_canManage) AddButton(buttons, "Yeni Satın Alma Siparişi", () => EditDraftAsync(null));
        }
        _state.SelectedIndex = 0;
        AddButton(buttons, Suppliers ? "Tedarikçi Detayları" : "Sipariş Detayları", OpenDetailsAsync);
        AddButton(buttons, "Önceki", async () => { if (_page > 1) { _page--; await LoadAsync(); } });
        AddButton(buttons, "Sonraki", async () => { if (_page * 25 < _total) { _page++; await LoadAsync(); } });
        AddButton(buttons, "Yenile", LoadAsync);
        _retry = AddButton(buttons, "Bekleyen İşlemi Yinele", async () =>
        {
            if (_pending is { } op) await SendAsync(op.Method, op.Path, op.Body, op.Key);
        });
        _retry.Enabled = _pending.HasValue;
    }

    private void Columns(params (string Field, string Label, string? Sort)[] columns)
    {
        foreach (var (field, label, sort) in columns)
        {
            var col = _rows.Columns.AddVisible(field, label);
            col.Tag = sort;
            col.Width = CrimsonTheme.Pixels(grid, field switch
            {
                "Number" or "Company" or "Supplier" => 168, "Date" or "Expected" or "Warehouse" => 122,
                "Total" or "Remaining" => 100, _ => 125
            });
            if (field is "Date" or "Expected")
            {
                col.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                col.DisplayFormat.FormatString = "dd.MM.yyyy";
            }
            else if (field == "Total")
            {
                col.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                col.DisplayFormat.FormatString = "N2";
            }
            col.OptionsColumn.AllowSort = sort is null ? DevExpress.Utils.DefaultBoolean.False : DevExpress.Utils.DefaultBoolean.True;
        }
    }

    private async Task LoadAsync()
    {
        var query = new List<string> { $"page={_page}" };
        if (_search.Text.Trim() is { Length: > 0 } term) query.Add("q=" + Uri.EscapeDataString(term));
        if (_sort is not null) query.Add("sort=" + _sort + "&desc=" + (_desc ? "true" : "false"));
        if (Suppliers)
        {
            if (_state.SelectedIndex > 0) query.Add("active=" + (_state.SelectedIndex == 1 ? "true" : "false"));
            var response = await Client.GetAsync<PageResult<SupplierRow>>(SuppliersPath + "?" + string.Join('&', query));
            _total = response.Total;
            grid.DataSource = response.Items.Select(x => new SupplierView(x.Id, x.Code, x.Company, x.Contact, x.Phone, x.Email,
                x.Active ? "Aktif" : "Pasif")).ToArray();
        }
        else
        {
            if (_supplierId is int supplier) query.Add("supplierId=" + supplier);
            if (_mode.SelectedIndex == 1) query.Add("status=Pending");
            else if (_state.SelectedIndex > 0) query.Add("status=" + (PurchaseStatus)_state.SelectedIndex);
            if (_mode.SelectedIndex == 2) query.Add("deliveries=true");
            if (_mode.SelectedIndex == 3) query.Add("received=true");
            var response = await Client.GetAsync<PageResult<PurchaseOrderRow>>(OrdersPath + "?" + string.Join('&', query));
            _total = response.Total;
            grid.DataSource = response.Items.Select(x => new OrderView(x.Id, x.Number, x.Supplier, x.Warehouse,
                x.OrderDate.ToDateTime(TimeOnly.MinValue), x.ExpectedDate?.ToDateTime(TimeOnly.MinValue), State(x.Status),
                x.OrderedTotalKurus / 100m, x.Remaining)).ToArray();
        }
        status.Text = _total == 0 ? "Kayıt bulunamadı." : $"Sayfa {_page} · {_total} sonuç";
    }

    private async Task EditSupplierAsync(int? id)
    {
        var path = id is int supplier ? SuppliersPath + "/" + supplier : SuppliersPath;
        var info = id.HasValue ? await Client.GetAsync<SupplierDetail>(path) : null;
        using var dialog = new SupplierEditor(info, readOnly: false);
        if (dialog.ShowDialog(DialogOwner) != DialogResult.OK) return;
        var result = await Client.CommandAsync<SupplierDetail>(id.HasValue ? HttpMethod.Put : HttpMethod.Post, path, dialog.Value());
        await LoadAsync();
        status.Text = $"Tedarikçi kaydedildi · {result.Supplier.Company}";
    }

    private async Task EditDraftAsync(PurchaseOrderDetail? detail)
    {
        var options = await Client.GetAsync<PurchaseOptions>(OrdersPath + "/options");
        using var dialog = new PurchaseDraftForm(Client, options, detail);
        if (dialog.ShowDialog(DialogOwner) != DialogResult.OK || dialog.Result is not { } body) return;
        await SendAsync(detail is null ? HttpMethod.Post : HttpMethod.Put,
            detail is null ? OrdersPath : OrdersPath + "/" + detail.Order.Id, body, Guid.NewGuid());
    }

    private async Task OpenDetailsAsync()
    {
        if (Suppliers && _rows.GetFocusedRow() is SupplierView supplier)
        {
            using var preview = new SupplierEditor(await Client.GetAsync<SupplierDetail>(SuppliersPath + "/" + supplier.Id), readOnly: true);
            preview.ShowDialog(DialogOwner);
            return;
        }
        if (_rows.GetFocusedRow() is not OrderView order) return;
        var path = OrdersPath + "/" + order.Id;
        var info = await Client.GetAsync<PurchaseOrderDetail>(path);
        using var dialog = new PurchaseDetailForm(info);
        if (dialog.ShowDialog(DialogOwner) != DialogResult.OK || dialog.Selected is not { } action) return;
        if (action == PurchaseAction.Edit)
        {
            await EditDraftAsync(info);
            return;
        }
        if (dialog.Command(this) is { } command)
            await SendAsync(HttpMethod.Post, path + "/" + Route(action), command, Guid.NewGuid());
    }

    private async Task SendAsync(HttpMethod method, string path, object body, Guid key)
    {
        if (_pending is { } prior && prior.Key != key)
        {
            StaffUi.Note(this, "Önce sonucu belirsiz olan işlemi aynı anahtarla yineleyin.");
            return;
        }
        _pending = (method, path, body, key);
        try
        {
            var result = await Client.CommandAsync<PurchaseResult>(method, path, body, key);
            _pending = null;
            await LoadAsync();
            status.Text = $"İşlem tamamlandı · {result.Number} · {State(result.Status)}";
        }
        catch (StaffApiException e) when ((int)e.Status < (int)HttpStatusCode.InternalServerError && e.Status != HttpStatusCode.RequestTimeout)
        {
            _pending = null;
            throw;
        }
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        var last = status.Text;
        status.Text = "Yükleniyor…";
        filters.Enabled = buttons.Enabled = grid.Enabled = false;
        try { await action(); }
        catch (Exception error)
        {
            status.Text = _pending is null ? "İşlem tamamlanamadı." : "Yanıt alınamadı. Bekleyen işlemi güvenle yineleyebilirsiniz.";
            StaffUi.Error(this, error);
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                if (status.Text == "Yükleniyor…") status.Text = last;
                filters.Enabled = buttons.Enabled = grid.Enabled = true;
                if (_retry is not null) _retry.Enabled = _pending.HasValue;
            }
        }
    }

    private SimpleButton AddButton(Control parent, string text, Func<Task> action)
    {
        var button = StaffUi.Button(text, primary: text is "Yeni Satın Alma Siparişi" or "Tedarikçi Ekle");
        button.Click += async (_, _) => await RunAsync(action);
        parent.Controls.Add(button);
        return button;
    }

    internal static string State(PurchaseStatus status) => status switch
    {
        PurchaseStatus.Draft => "Taslak", PurchaseStatus.Pending => "Onay Bekliyor", PurchaseStatus.Approved => "Onaylandı",
        PurchaseStatus.Rejected => "Reddedildi", PurchaseStatus.Ordered => "Sipariş Verildi",
        PurchaseStatus.PartlyReceived => "Kısmen Teslim Alındı", PurchaseStatus.Completed => "Tamamlandı",
        PurchaseStatus.Cancelled => "İptal Edildi", _ => "Bilinmiyor"
    };

    internal static string Caption(PurchaseAction action) => action switch
    {
        PurchaseAction.Create => "Taslak Oluşturuldu", PurchaseAction.Edit => "Taslağı Düzenle", PurchaseAction.Submit => "Onaya Gönder",
        PurchaseAction.Recommend => "Öneri Gönder", PurchaseAction.Approve => "Onayla", PurchaseAction.Reject => "Reddet",
        PurchaseAction.Order => "Sipariş Verildi Olarak İşaretle", PurchaseAction.Receive => "Mal Kabul",
        PurchaseAction.ReportDifference => "Teslimat Farkı Bildir", PurchaseAction.Cancel => "İptal Et", _ => "İşlem"
    };

    private static string Route(PurchaseAction action) => action switch
    {
        PurchaseAction.Submit => "submit", PurchaseAction.Recommend => "recommendations", PurchaseAction.Approve => "approve",
        PurchaseAction.Reject => "reject", PurchaseAction.Order => "order", PurchaseAction.Receive => "receipts",
        PurchaseAction.ReportDifference => "differences", PurchaseAction.Cancel => "cancel", _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private sealed record SupplierView(int Id, string Code, string Company, string? Contact, string? Phone, string? Email, string Status);
    private sealed record OrderView(int Id, string Number, string Supplier, string Warehouse, DateTime Date, DateTime? Expected,
        string Status, decimal Total, int Remaining);
}
