using System.Net;
using System.Net.Http;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.TransferUi;

internal sealed partial class StockRequestsForm : CrimsonForm
{
    private const string Resource = "/stock-requests";
    private readonly StaffApiClient? _client;
    private readonly GridView _rows = new();
    private readonly ComboBoxEdit _mode = Choice("Talep görünümü");
    private readonly ComboBoxEdit _state = Choice("Talep durumu");
    private readonly ComboBoxEdit _site = Choice("Konum");
    private readonly TextEdit _search = new() { AccessibleName = "Talep numarası veya SKU", Width = 180 };
    private WorkLocation[] _sites = [];
    private int _page = 1;
    private int _total;
    private bool _busy;
    private (string Path, object Body, Guid Key)? _pending;
    private SimpleButton? _retry;

    public StockRequestsForm()
    {
        InitializeComponent();
        DesktopLayout.StyleToolbar(filters);
    }

    internal StockRequestsForm(StaffApiClient client, StaffProfile profile) : this()
    {
        _client = client;
        StaffUi.Fill(_mode, ["Stok Talepleri", "Stok Taleplerim", "Talep Onayları", "Sevkiyat",
            "Bekleyen Teslimatlar", "Yoldaki Ürünler", "Transfer Geçmişi"]);
        _mode.SelectedIndex = 0;
        StaffUi.Fill(_state, new[] { "Tüm durumlar" }.Concat(Enum.GetValues<TransferStatus>().Select(State)));
        _state.SelectedIndex = 0;
        _sites = profile.Locations.OrderBy(x => x.Name).ToArray();
        StaffUi.Fill(_site, new[] { "Tüm konumlar" }.Concat(_sites.Select(x => x.Name)));
        _site.SelectedIndex = 0;
        _search.Properties.NullValuePrompt = "Talep numarası veya SKU";
        filters.Controls.AddRange([_mode, _state, _site, _search]);
        Button(filters, "Ara / Filtrele", async () => { _page = 1; await LoadAsync(); });
        _mode.SelectedIndexChanged += async (_, _) => await RunAsync(async () => { _page = 1; await LoadAsync(); });
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await RunAsync(async () => { _page = 1; await LoadAsync(); });
        };
        ConfigureGrid(grid, _rows, (nameof(DisplayRow.Number), "Talep No"), (nameof(DisplayRow.RequestedBy), "Talep Eden"),
            (nameof(DisplayRow.Source), "Kaynak Depo"), (nameof(DisplayRow.Destination), "Hedef Reyon"),
            (nameof(DisplayRow.Status), "Durum"), (nameof(DisplayRow.Transit), "Yoldaki Ürünler"),
            (nameof(DisplayRow.UpdatedAt), "Güncellenme"));
        if (profile.Permissions.Contains(TransferPermissions.Request)) Button(buttons, "Stok Talebi Oluştur", CreateAsync);
        Button(buttons, "Talep Detayları", DetailAsync);
        Button(buttons, "Önceki", async () => { if (_page > 1) { _page--; await LoadAsync(); } });
        Button(buttons, "Sonraki", async () => { if (_page * 25 < _total) { _page++; await LoadAsync(); } });
        Button(buttons, "Yenile", LoadAsync);
        _retry = Button(buttons, "Bekleyen İşlemi Yinele", async () =>
        {
            if (_pending is { } pending) await SendAsync(pending.Path, pending.Body, pending.Key);
        });
        _retry.Enabled = false;
        Studio.Pair(layout,grid,1,Studio.Inspector(grid,_rows,"Talep bilgileri","transfer",async()=>await RunAsync(DetailAsync)));
        _rows.DoubleClick += async (_, _) => await RunAsync(DetailAsync);
        Shown += async (_, _) => await RunAsync(LoadAsync);
    }

    private StaffApiClient Client => _client ?? throw new InvalidOperationException("Sunucu istemcisi tanımlı değil.");

    private async Task LoadAsync()
    {
        var query = new List<string> { $"page={_page}" };
        if (_search.Text.Trim() is { Length: > 0 } q) query.Add("q=" + Uri.EscapeDataString(q));
        if (_site.SelectedIndex > 0) query.Add("site=" + _sites[_site.SelectedIndex - 1].Id);
        var mode = _mode.SelectedIndex;
        var state = mode switch
        {
            2 => TransferStatus.Pending, _ when _state.SelectedIndex > 0 => (TransferStatus?)_state.SelectedIndex, _ => null
        };
        if (state.HasValue) query.Add("status=" + state.Value);
        if (mode == 1) query.Add("mine=true");
        if (mode == 3) query.Add("readyToShip=true");
        if (mode is 4 or 5) query.Add("transit=true");
        if (mode == 6) query.Add("closed=true");
        var response = await Client.GetAsync<PageResult<StockRequestRow>>(Resource + "?" + string.Join('&', query));
        _total = response.Total;
        grid.DataSource = response.Items.Select(x => new DisplayRow(x.Id, x.Number, x.RequestedBy, x.Source, x.Destination,
            State(x.Status), x.Transit, x.UpdatedAt.ToLocalTime())).ToArray();
        status.Text = _total == 0 ? "Kayıt bulunamadı." : $"Sayfa {_page} · {_total} sonuç";
    }

    private async Task CreateAsync()
    {
        var options = await Client.GetAsync<TransferOptions>(Resource + "/options");
        using var dialog = new NewStockRequestForm(Client, options);
        if (dialog.ShowDialog(DialogOwner) == DialogResult.OK && dialog.Value is { } input)
            await SendAsync(Resource, input, Guid.NewGuid());
    }

    private async Task DetailAsync()
    {
        if (_rows.GetFocusedRow() is not DisplayRow selection) { StaffUi.Note(this, "Önce talep seçin."); return; }
        var path = $"{Resource}/{selection.Id}";
        var current = await Client.GetAsync<StockRequestDetail>(path);
        using var dialog = new StockRequestDetailForm(current);
        if (dialog.ShowDialog(DialogOwner) != DialogResult.OK || dialog.SelectedAction is not { } action) return;
        var command = dialog.GetCommand(this);
        if (command is not null) await SendAsync(path + "/" + Route(action), command, Guid.NewGuid());
    }

    private async Task SendAsync(string path, object body, Guid key)
    {
        if (_pending is { } prior && prior.Key != key)
        {
            StaffUi.Note(this, "Önce bekleyen işlemi aynı anahtarla yineleyin.");
            return;
        }
        _pending = (path, body, key);
        try
        {
            var result = await Client.CommandAsync<StockRequestResult>(HttpMethod.Post, path, body, key);
            _pending = null;
            await LoadAsync();
            status.Text = $"İşlem tamamlandı · {result.Number} · {State(result.Status)}";
        }
        catch (StaffApiException error) when ((int)error.Status < (int)HttpStatusCode.InternalServerError)
        {
            _pending = null;
            throw;
        }
    }

    private async Task RunAsync(Func<Task> run)
    {
        if (_busy) return;
        _busy = true;
        var previousStatus = status.Text;
        filters.Enabled = buttons.Enabled = grid.Enabled = false;
        status.Text = "Yükleniyor…";
        try { await run(); }
        catch (Exception error)
        {
            status.Text = _pending is null ? "İşlem tamamlanamadı." : "Sonuç alınamadı. Bekleyen işlemi güvenle yineleyebilirsiniz.";
            StaffUi.Error(this, error);
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                if (status.Text == "Yükleniyor…") status.Text = previousStatus;
                filters.Enabled = buttons.Enabled = grid.Enabled = true;
                if (_retry is not null) _retry.Enabled = _pending.HasValue;
            }
        }
    }

    private SimpleButton Button(Control parent, string title, Func<Task> run)
    {
        var button = StaffUi.Button(title);
        button.Click += async (_, _) => await RunAsync(run);
        parent.Controls.Add(button);
        return button;
    }

    internal static ComboBoxEdit Choice(string label)
    {
        var combo = new ComboBoxEdit { AccessibleName = label, Width = 155 };
        combo.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        return combo;
    }

    internal static void ConfigureGrid(GridControl grid, GridView rows, params (string Field, string Label)[] columns)
    {
        grid.MainView = rows;
        grid.ViewCollection.Add(rows);
        rows.OptionsBehavior.Editable = false;
        rows.OptionsView.ShowGroupPanel = false;
        rows.OptionsView.ColumnAutoWidth = false;
        foreach (var (field, label) in columns)
        {
            var column = rows.Columns.AddVisible(field, label);
            column.Width = field is "Number" or "Status" or "Name" ? 215 : 125;
            column.OptionsColumn.AllowSort = DevExpress.Utils.DefaultBoolean.False;
        }
    }

    internal static string State(TransferStatus state) => state switch
    {
        TransferStatus.Draft => "Taslak", TransferStatus.Pending => "Onay Bekliyor", TransferStatus.Approved => "Onaylandı",
        TransferStatus.PartlyApproved => "Kısmen Onaylandı", TransferStatus.Rejected => "Reddedildi", TransferStatus.Preparing => "Hazırlanıyor",
        TransferStatus.PartlyShipped => "Kısmen Sevk Edildi", TransferStatus.Shipped => "Sevk Edildi / Yolda",
        TransferStatus.PartlyReceived => "Kısmen Teslim Alındı", TransferStatus.Completed => "Tamamlandı",
        TransferStatus.Cancelled => "İptal Edildi", _ => "Bilinmiyor"
    };

    internal static string Caption(TransferAction action) => action switch
    {
        TransferAction.Create => "Taslak Oluşturuldu", TransferAction.Submit => "Onaya Gönder", TransferAction.Decide => "Onayla / Reddet",
        TransferAction.Prepare => "Hazırlamaya Başla", TransferAction.Ship => "Sevkiyat", TransferAction.Receive => "Teslim Al",
        TransferAction.Cancel => "İptal Et", TransferAction.ReportDifference => "Teslimat Farkı Bildir",
        TransferAction.ReturnToSource => "Depoya İadeyi Onayla", TransferAction.WriteOff => "Kayıp Farkını Onayla",
        TransferAction.Recommend => "Öneri Gönder", _ => "İşlem"
    };

    private static string Route(TransferAction action) => action switch
    {
        TransferAction.Submit => "submit", TransferAction.Decide => "decision", TransferAction.Prepare => "prepare",
        TransferAction.Ship => "shipments", TransferAction.Receive => "receipts", TransferAction.Cancel => "cancel",
        TransferAction.ReportDifference => "differences", TransferAction.ReturnToSource => "returns",
        TransferAction.WriteOff => "write-offs", TransferAction.Recommend => "recommendations",
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private sealed record DisplayRow(int Id, string Number, string RequestedBy, string Source, string Destination,
        string Status, int Transit, DateTimeOffset UpdatedAt);
}
