using System.Net;
using System.Net.Http;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.SalesUi;

internal sealed partial class SalesWorkspace : CrimsonForm
{
    internal const string Orders = "/sales/requests";
    internal const string Sales = "/sales";
    private readonly StaffApiClient? _client;
    private readonly ComboBoxEdit _mode = StockRequestsForm.Choice("Satış görünümü");
    private readonly ComboBoxEdit _site = StockRequestsForm.Choice("Satış konumu");
    private readonly TextEdit _term = new() { AccessibleName = "Satış veya ürün ara", Width = 185 };
    private readonly GridView _rows = new();
    private WorkLocation[] _sites = [];
    private int _page = 1;
    private int _total;
    private bool _busy, _queueRequested, _ready;
    private SimpleButton? _retry;
    private Panel? _preview;
    private readonly bool _showCollection;
    private int _previewVersion;
    private (HttpMethod Method, string Path, object Input, Guid Key)? _pending;

    public SalesWorkspace()
    {
        InitializeComponent();
        DesktopLayout.StyleToolbar(filters);
    }

    internal SalesWorkspace(StaffApiClient client, StaffProfile profile, bool returnsFirst = false) : this()
    {
        _client = client;
        _showCollection=profile.Permissions.Contains(InventoryPermissions.CatalogRead) && profile.Permissions.Contains(InventoryPermissions.InventoryRead);
        var seller = profile.Permissions.Contains(SalesPermissions.Sell);
        Text = seller ? "Satış Danışmanı Paneli" : profile.Permissions.Contains(SalesPermissions.Checkout) ? "Kasa Paneli" : "Satış ve İade Denetimi";
        StaffUi.Fill(_mode, seller ? ["Satış Taleplerim", "Bekleyen Satış Talepleri"] :
            ["Bekleyen Satış Talepleri", "Tüm Satış Talepleri", "Satış Geçmişi", "Bekleyen İade Talepleri", "İade İşlemleri"]);
        _mode.SelectedIndex = returnsFirst && !seller ? 3 : 0;
        _term.Properties.NullValuePrompt = "Fiş, talep, SKU veya ürün";
        filters.Controls.AddRange([_mode, _site, _term]);
        CrimsonTheme.WithButton(Button(filters, "Ara / Filtrele", async () => { _page = 1; await LoadAsync(); }), icon: "search");
        if (seller) CrimsonTheme.WithButton(Button(buttons, "Yeni Satış Talebi", () => EditAsync(null)), true, "sale");
        if (AssistantCapabilities.CanUseSizeGuide(profile))
            CrimsonTheme.WithButton(Button(buttons, AssistantCapabilities.SizeGuideTitle, OpenSizeGuideAsync), icon: "fit");
        CrimsonTheme.WithButton(Button(buttons, "Satış Detayları", OpenAsync), !seller, "sale");
        Button(buttons, "Önceki", async () => { if (_page > 1) { _page--; await LoadAsync(); } });
        Button(buttons, "Sonraki", async () => { if (_page * 25 < _total) { _page++; await LoadAsync(); } });
        CrimsonTheme.WithButton(Button(buttons, "Yenile", LoadAsync), icon: "refresh");
        _retry = Button(buttons, "Bekleyen İşlemi Yinele", async () =>
        {
            if (_pending is { } pending) await SendAsync(pending.Method, pending.Path, pending.Input, pending.Key);
        });
        _retry.Enabled = false;
        grid.MainView = _rows;
        grid.ViewCollection.Add(_rows);
        _rows.OptionsBehavior.Editable = false;
        _rows.OptionsView.ShowGroupPanel = false;
        _rows.OptionsView.ColumnAutoWidth = false;
        _rows.OptionsView.AllowHtmlDrawHeaders = false;
        _rows.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName is "Number" or "Receipt" && e.Value is string number)
                e.DisplayText = DesktopLayout.CompactReference(number);
        };
        _term.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            await RunAsync(async () => { _page = 1; await LoadAsync(); });
        };
        _mode.SelectedIndexChanged += async (_, _) => await RunAsync(async () => { _page = 1; await LoadAsync(); });
        if (profile.Permissions.Contains(SalesPermissions.Checkout)) AddCashierPreview();
        else Studio.Pair(layout,grid,1,Studio.Inspector(grid,_rows,returnsFirst?"İade özeti":"Satış özeti",returnsFirst?"back":"sale",async()=>await RunAsync(OpenAsync)),30);
        _rows.DoubleClick += async (_, _) => await RunAsync(OpenAsync);
        Shown += async (_, _) => await RunAsync(async () =>
        {
            _sites = await Client.GetAsync<WorkLocation[]>(Orders + "/locations");
            StaffUi.Fill(_site, new[] { "Tüm konumlar" }.Concat(_sites.Select(x => x.Name)));
            _site.SelectedIndex = 0;
            _ready = true;
            if (_queueRequested) await LoadQueueAsync();
            else await LoadAsync();
        });
    }

    internal void ShowQueue()
    {
        _queueRequested = true;
        if (_ready && !_busy) _ = RunAsync(LoadQueueAsync);
    }

    private async Task LoadQueueAsync()
    {
        _queueRequested = false;
        _term.Text = "";
        _site.SelectedIndex = 0;
        _mode.SelectedItem = "Bekleyen Satış Talepleri";
        _page = 1;
        await LoadAsync();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F3 && _term.CanFocus) return _term.Focus();
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private StaffApiClient Client => _client ?? throw new InvalidOperationException("Sunucu istemcisi tanımlı değil.");

    private async Task LoadAsync()
    {
        var mode = (string?)_mode.SelectedItem;
        var q = new List<string> { $"page={_page}" };
        if (_term.Text.Trim() is { Length: > 0 } text) q.Add("q=" + Uri.EscapeDataString(text));
        if (_site.SelectedIndex > 0) q.Add($"locationId={_sites[_site.SelectedIndex - 1].Id}");
        _rows.Columns.Clear();
        if (mode is "Bekleyen İade Talepleri" or "İade İşlemleri")
        {
            if (mode == "Bekleyen İade Talepleri") q.Add("returnState=Pending");
            var response = await Client.GetAsync<PageResult<SaleReturnRow>>(Sales + "/returns?" + string.Join('&', q));
            _total = response.Total;
            Columns(("Number", "İade Numarası"), ("Receipt", "Fiş Numarası"), ("Location", "Konum"),
                ("Employee", "İade Talep Eden"), ("Status", "Durum"), ("Total", "Toplam (TL)"), ("Updated", "Tarih"));
            grid.DataSource = response.Items.Select(x => new RefundView(x.Id, x.Number ?? "—", x.ReceiptNumber, x.Location, x.Employee,
                RefundLabel(x.Status), x.TotalKurus / 100m, x.CreatedAt.ToLocalTime())).ToArray();
        }
        else
        {
            if (mode == "Bekleyen Satış Talepleri") q.Add("status=Queued");
            if (mode == "Satış Geçmişi") q.Add("status=Completed");
            var response = await Client.GetAsync<PageResult<SaleRequestRow>>(Orders + "?" + string.Join('&', q));
            _total = response.Total;
            Columns(("Number", "Talep No"), ("Location", "Satış Konumu"), ("Seller", "Satış Danışmanı"), ("Status", "Durum"),
                ("Total", "Toplam (TL)"), ("Updated", "Güncellenme"));
            grid.DataSource = response.Items.Select(x => new OrderView(x.Id, x.Number, x.Location, x.Seller,
                StateLabel(x.Status), x.EstimatedKurus / 100m, x.UpdatedAt.ToLocalTime())).ToArray();
        }
        status.Text = _total == 0 ? "Kayıt bulunamadı." : $"Sayfa {_page} · {_total} sonuç";
        if (_preview is not null) _ = LoadPreviewAsync();
    }

    private void AddCashierPreview()
    {
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        split.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        var preview = _preview = new Panel { Dock = DockStyle.Fill, AccessibleName = "Seçili satış özeti" };
        CrimsonTheme.WithCard(preview);
        layout.Controls.Remove(grid);
        split.Controls.Add(grid, 0, 0);
        split.Controls.Add(preview, 1, 0);
        layout.Controls.Add(split, 0, 1);
        void Fit()
        {
            var stacked = split.ClientSize.Width < CrimsonTheme.Pixels(this, 880);
            var columnWidth = stacked ? 0 : CrimsonTheme.Pixels(this, 278);
            var rowHeight = stacked ? CrimsonTheme.Pixels(this, Math.Clamp(split.ClientSize.Height * 96 / DeviceDpi / 3, 76, 148)) : 0;
            if (split.ColumnStyles[1].Width == columnWidth && split.RowStyles[1].Height == rowHeight) return;
            split.SuspendLayout();
            try
            {
                split.SetCellPosition(preview, new TableLayoutPanelCellPosition(stacked ? 0 : 1, stacked ? 1 : 0));
                split.ColumnStyles[1].Width = columnWidth;
                split.RowStyles[1].Height = rowHeight;
                preview.Margin = stacked ? new Padding(0, CrimsonTheme.Gap, 0, 0) : new Padding(CrimsonTheme.Gap, 0, 0, 0);
            }
            finally { split.ResumeLayout(); }
        }
        split.SizeChanged += (_, _) => Fit();
        DpiChanged += (_, _) => Fit();
        Fit();
        _rows.FocusedRowChanged += (_, _) => _ = LoadPreviewAsync();
        SetPreview("Satış seçin", null, "Satış ve iade özetleri burada görünür.");
    }

    private async Task LoadPreviewAsync()
    {
        var version = ++_previewVersion;
        if (_rows.GetFocusedRow() is RefundView refund)
        {
            SetPreview(refund.Number, refund.Total, refund.Status + " · " + refund.Location);
            return;
        }
        if (_rows.GetFocusedRow() is not OrderView order)
        {
            SetPreview("Satış seçin", null, "Kuyruktaki satışlar ve iadeler burada görünür.");
            return;
        }
        SetPreview(order.Number, order.Total, order.Status + " · " + order.Location);
        try
        {
            await Task.Delay(180);
            if (IsDisposed || version != _previewVersion) return;
            var selected = await Client.GetAsync<SaleRequestDetail>(Orders + "/" + order.Id);
            if (IsDisposed || version != _previewVersion) return;
            var lines = selected.Items.Take(7).Select(item => $"{item.Quantity} × {item.Name}\n{item.Size} / {item.Color} · {item.CurrentKurus / 100m:N2} ₺");
            var summary = string.Join("\n", lines);
            if (selected.Items.Length > 7) summary += $"\n+ {selected.Items.Length - 7} kalem";
            SetPreview(order.Number, order.Total, order.Status + " · " + order.Location + "\n\n" + summary);
        }
        catch (StaffApiException)
        {
            if (!IsDisposed && version == _previewVersion) SetPreview(order.Number, order.Total, "Satış ayrıntıları alınamadı.");
        }
    }

    private void SetPreview(string title, decimal? total, string detail)
    {
        if (_preview is not { IsDisposed: false } panel) return;
        panel.SuspendLayout();
        try
        {
            foreach (Control child in panel.Controls.Cast<Control>().ToArray()) child.Dispose();
            var body = StaffUi.Layout(panel);
            body.Padding = new Padding(CrimsonTheme.SectionGap, CrimsonTheme.Gap, CrimsonTheme.SectionGap, CrimsonTheme.Gap);
            body.Add(Studio.Badge("sale",_rows.GetFocusedRow() is RefundView?"İADE ÖZETİ":"SATIŞ ÖZETİ"));
            if (total is not null) body.Add(CrimsonTheme.Label($"{total:N2} ₺", CrimsonTheme.Metric));
            body.Add(DesktopLayout.DocumentReference(title));
            body.Add(CrimsonTheme.Label(detail, CrimsonTheme.Body, muted: true));
        }
        finally { panel.ResumeLayout(); }
    }

    private void Columns(params (string Field, string Caption)[] values)
    {
        foreach (var (field, caption) in values)
        {
            var column = _rows.Columns.AddVisible(field, caption);
            column.Width = CrimsonTheme.Pixels(grid, field switch
            {
                "Number" or "Receipt" => 115, "Location" or "Seller" or "Employee" => 120,
                "Status" => 148, "Total" => 91, "Updated" => 120, _ => 123
            });
            if (field == "Total")
            {
                column.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                column.DisplayFormat.FormatString = "N2";
            }
            column.OptionsColumn.AllowSort = DevExpress.Utils.DefaultBoolean.False;
        }
    }

    internal async Task StartSaleAsync(SizeGuideSelection? selection)
    {
        try
        {
            if (_sites.Length == 0) _sites = await Client.GetAsync<WorkLocation[]>(Orders + "/locations");
            if (!IsDisposed) await EditAsync(null, selection);
        }
        catch (Exception error) { if (!IsDisposed) StaffUi.Error(DialogOwner, error); }
    }

    internal async Task OpenSizeGuideAsync()
    {
        if (_sites.Length == 0)
        {
            try { _sites = await Client.GetAsync<WorkLocation[]>(Orders + "/locations"); }
            catch (Exception error) { StaffUi.Error(DialogOwner, error); return; }
        }
        var currentSite = _site.SelectedIndex > 0 ? _sites[_site.SelectedIndex - 1].Id : (int?)null;
        using var guide = new SizeGuideForm(Client, _sites, currentSite);
        if (guide.ShowDialog(DialogOwner) == DialogResult.OK && guide.Selection is { } selection)
            await EditAsync(null, selection);
    }

    private async Task EditAsync(SaleRequestDetail? existing, SizeGuideSelection? recommendation = null)
    {
        using var editor = new SaleCartForm(Client, _sites, existing, recommendation, _showCollection);
        if (editor.ShowDialog(DialogOwner) != DialogResult.OK || editor.Result is not { } cart) return;
        await SendAsync(existing is null ? HttpMethod.Post : HttpMethod.Put,
            existing is null ? Orders : Orders + "/" + existing.Request.Id, cart, Guid.NewGuid());
    }

    private async Task OpenAsync()
    {
        if (_rows.GetFocusedRow() is RefundView refund)
        {
            var path = Sales + "/returns/" + refund.Id;
            var detail = await Client.GetAsync<SaleReturnDetail>(path);
            using var dialog = new SaleReturnReviewForm(detail);
            if (dialog.ShowDialog(DialogOwner) == DialogResult.OK && dialog.Action is { } action &&
                dialog.Command(this) is { } cmd)
                await SendAsync(HttpMethod.Post, path + "/" + Route(action), cmd, Guid.NewGuid());
            return;
        }

        if (_rows.GetFocusedRow() is not OrderView order) return;
        var resource = Orders + "/" + order.Id;
        var snapshot = await Client.GetAsync<SaleRequestDetail>(resource);
        var canReadReceipt = _mode.Properties.Items.Count > 1;
        if (snapshot.Request.SaleId is int finished && canReadReceipt)
        {
            await OpenReceiptAsync(finished);
            return;
        }
        using var details = new SaleRequestForm(snapshot);
        if (details.ShowDialog(DialogOwner) != DialogResult.OK || details.Action is not { } selected) return;
        if (selected == SalesAction.Edit) await EditAsync(snapshot);
        else if (details.Command(this) is { } input) await SendAsync(HttpMethod.Post, resource + "/" + Route(selected), input, Guid.NewGuid());
    }

    private async Task OpenReceiptAsync(int id)
    {
        var sale = await Client.GetAsync<SaleReceipt>($"{Sales}/{id}/receipt");
        using var logo = DesktopAppearance.Current.OpenLogo();
        using var receipt = new SaleReceiptForm(sale, logo);
        if (receipt.ShowDialog(DialogOwner) != DialogResult.OK || !sale.CanRequestReturn) return;
        using var editor = new SaleReturnEditor(sale);
        if (editor.ShowDialog(DialogOwner) == DialogResult.OK && editor.Result is { } refund)
            await SendAsync(HttpMethod.Post, $"{Sales}/{id}/returns", refund, Guid.NewGuid());
    }

    private async Task SendAsync(HttpMethod method, string path, object input, Guid key)
    {
        if (_pending is { } earlier && earlier.Key != key)
        {
            StaffUi.Note(this, "Önce sonucu belirsiz olan işlemi aynı anahtarla yineleyin.");
            return;
        }
        _pending = (method, path, input, key);
        SaleResult result;
        try { result = await Client.CommandAsync<SaleResult>(method, path, input, key); }
        catch (StaffApiException e) when ((int)e.Status < (int)HttpStatusCode.InternalServerError && e.Status != HttpStatusCode.RequestTimeout)
        {
            _pending = null;
            throw;
        }
        _pending = null;
        await LoadAsync();
        if (result.Status == SaleStatus.NeedsReview)
        {
            status.Text = "Fiyat veya stok değişti. Talep satıcının incelemesine döndü.";
            using var review = new SaleRequestForm(await Client.GetAsync<SaleRequestDetail>(Orders + "/" + result.RequestId));
            review.ShowDialog(DialogOwner);
        }
        else if (path.EndsWith("/confirm", StringComparison.Ordinal) && result.SaleId is int sale)
        {
            status.Text = "Satış kaydedildi · " + result.ReceiptNumber;
            await OpenReceiptAsync(sale);
        }
        else status.Text = result.ReturnState is { } returned ? "İade · " + RefundLabel(returned) : "İşlem tamamlandı · " + StateLabel(result.Status);
    }

    private SimpleButton Button(Control parent, string caption, Func<Task> action)
    {
        var control = StaffUi.Button(caption, primary: caption is "Yeni Satış Talebi" or "Satış Detayları");
        control.Click += async (_, _) => await RunAsync(action);
        parent.Controls.Add(control);
        return control;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        var before = status.Text;
        status.Text = "Yükleniyor…";
        filters.Enabled = buttons.Enabled = grid.Enabled = false;
        try { await action(); }
        catch (Exception ex)
        {
            status.Text = _pending is null ? "İşlem tamamlanamadı." : "Yanıt alınamadı. Bekleyen işlemi güvenle yineleyebilirsiniz.";
            StaffUi.Error(this, ex);
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                if (_ready && _queueRequested) BeginInvoke(() => _ = RunAsync(LoadQueueAsync));
                if (status.Text == "Yükleniyor…") status.Text = before;
                filters.Enabled = buttons.Enabled = grid.Enabled = true;
                if (_retry is not null) _retry.Enabled = _pending.HasValue;
            }
        }
    }

    internal static string StateLabel(SaleStatus state) => state switch
    {
        SaleStatus.Draft => "Taslak", SaleStatus.Queued => "Kasada Bekliyor", SaleStatus.NeedsReview => "Yeniden İncelenecek",
        SaleStatus.Completed => "Tamamlandı", SaleStatus.Cancelled => "İptal Edildi", SaleStatus.Rejected => "Reddedildi", _ => "Bilinmiyor"
    };
    internal static string RefundLabel(ReturnStatus state) => state switch
    {
        ReturnStatus.Pending => "Onay Bekliyor", ReturnStatus.Approved => "Onaylandı", ReturnStatus.Rejected => "Reddedildi", _ => "Bilinmiyor"
    };
    internal static string ConditionLabel(ReturnCondition condition) => condition == ReturnCondition.Damaged ? "Hasarlı / Ayrıldı" : "Satılabilir";
    internal static string Caption(SalesAction action) => action switch
    {
        SalesAction.Create => "Taslak Oluşturuldu", SalesAction.Edit => "Sepeti Düzenle", SalesAction.Send => "Kasaya Gönder",
        SalesAction.Confirm => "Satışı Tamamla", SalesAction.Reject => "Satışı Reddet", SalesAction.Cancel => "İptal Et",
        SalesAction.OpenReturn => "İade Talebi", SalesAction.RecommendReturn => "Öneri Gönder",
        SalesAction.ApproveReturn => "İadeyi Onayla", SalesAction.RejectReturn => "İadeyi Reddet", _ => "İşlem"
    };

    private static string Route(SalesAction action) => action switch
    {
        SalesAction.Send => "send", SalesAction.Confirm => "confirm", SalesAction.Reject or SalesAction.RejectReturn => "reject",
        SalesAction.Cancel => "cancel", SalesAction.RecommendReturn => "recommend", SalesAction.ApproveReturn => "approve",
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
    private sealed record OrderView(int Id, string Number, string Location, string Seller, string Status, decimal Total, DateTimeOffset Updated);
    private sealed record RefundView(int Id, string Number, string Receipt, string Location, string Employee, string Status, decimal Total, DateTimeOffset Updated);
}
