using System.Net.Http;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.OperationsUi;

internal sealed class NoticeForm : CrimsonForm
{
    internal void SelectRead(bool read) => _mode.SelectedIndex = read ? 2 : 1;
    private readonly StaffApiClient? _client;
    private readonly Action? _changed;
    private readonly GridControl _grid = new() { Dock = DockStyle.Fill, AccessibleName = "Bildirim Listesi" };
    private readonly GridView _view = new();
    private readonly LabelControl _detailTitle = CrimsonTheme.Label("Bildirim seçin", CrimsonTheme.Section);
    private readonly LabelControl _detailBody = CrimsonTheme.Label("", muted: true);
    private readonly ComboBoxEdit _mode = StockRequestsForm.Choice("Okuma durumu");
    private readonly TextEdit _search = new() { AccessibleName = "Bildirim Ara", Width = 140 };
    private readonly TextEdit _kind = new() { AccessibleName = "Bildirim Türü", Width = 135 };
    private readonly DateEdit _from = DesktopLayout.DateInput("Başlangıç", optional: true);
    private readonly DateEdit _to = DesktopLayout.DateInput("Bitiş", optional: true);
    private readonly LabelControl _status = new() { AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly FlowLayoutPanel _top = new() { Dock = DockStyle.Fill, AutoSize = true };
    private readonly FlowLayoutPanel _buttons = new() { Dock = DockStyle.Fill, AutoSize = true };
    private int _page = 1;
    private int _total;
    private bool _busy;

    public NoticeForm()
    {
        Text = "Bildirim Merkezi";
        ClientSize = new Size(1000, 590);
        MinimumSize = new Size(690, 430);
        StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(CrimsonTheme.Gutter), ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        DesktopLayout.StyleToolbar(_top);
        layout.Controls.Add(_top, 0, 0);
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        split.Controls.Add(_grid, 0, 0);
        var preview = new Panel { Dock = DockStyle.Fill, MinimumSize = new Size(0, 0), Margin = new Padding(10, 0, 0, 0) };
        CrimsonTheme.WithCard(preview);
        var details = StaffUi.Layout(preview);
        details.Add(Studio.Badge("bell","BİLDİRİM"));
        details.Add(_detailTitle);
        details.Add(_detailBody);
        split.Controls.Add(preview, 1, 0);
        layout.Controls.Add(split, 0, 1);
        layout.Controls.Add(_buttons, 0, 2);
        layout.Controls.Add(_status, 0, 3);
        Controls.Add(layout);
    }

    internal NoticeForm(StaffApiClient client, Action changed) : this()
    {
        _client = client;
        _changed = changed;
        StaffUi.Fill(_mode, ["Tüm Bildirimler", "Okunmamış Bildirimler", "Okunmuş Bildirimler"]);
        _mode.SelectedIndex = 0;
        _search.Properties.NullValuePrompt = "Başlık veya içerik";
        _kind.Properties.NullValuePrompt = "Bildirim türü";
        _top.Controls.AddRange([_mode, _search, _kind, _from, _to]);
        Button(_top, "Ara / Filtrele", async () => { _page = 1; await LoadPageAsync(); });
        StockRequestsForm.ConfigureGrid(_grid, _view, ("Title", "Bildirim"), ("Kind", "Tür"), ("Level", "Önem"),
            ("Created", "Tarih"), ("Read", "Okundu"));
        _view.OptionsView.ColumnAutoWidth = true;
        _view.Columns["Title"].Width = 187;
        _view.Columns["Kind"].Width = 74;
        _view.Columns["Level"].Width = 122;
        _view.Columns["Created"].Width = 118;
        _view.Columns["Read"].Width = 96;
        _view.FocusedRowChanged += (_, _) => Preview();
        Button(_buttons, "Bildirim Detayları", OpenAsync);
        Button(_buttons, "Okundu Olarak İşaretle", async () =>
        {
            if (_view.GetFocusedRow() is DisplayRow row) await MarkAsync(row.Id);
        });
        Button(_buttons, "Tümünü Okundu Olarak İşaretle", async () =>
        {
            if (XtraMessageBox.Show(this, "Tüm bildirimler okundu olarak işaretlensin mi?", "Bildirimler", MessageBoxButtons.YesNo) == DialogResult.Yes)
                await MarkAsync(null);
        });
        Button(_buttons, "Önceki", async () => { if (_page > 1) { _page--; await LoadPageAsync(); } });
        Button(_buttons, "Sonraki", async () => { if (_page * 25 < _total) { _page++; await LoadPageAsync(); } });
        Button(_buttons, "Yenile", LoadPageAsync);
        _mode.SelectedIndexChanged += async (_, _) => await RunAsync(async () => { _page = 1; await LoadPageAsync(); });
        _view.DoubleClick += async (_, _) => await RunAsync(OpenAsync);
        Shown += async (_, _) => await RunAsync(LoadPageAsync);
    }

    internal void RefreshFromSignal()
    {
        if (IsHandleCreated && !IsDisposed)
            BeginInvoke((Action)(async () => await RunAsync(LoadPageAsync)));
    }

    private StaffApiClient Client => _client!;
    private async Task LoadPageAsync()
    {
        var filter = _mode.SelectedIndex;
        var args = new List<string> { $"page={_page}" };
        if (_mode.SelectedIndex > 0) args.Add(_mode.SelectedIndex == 1 ? "unread=true" : "unread=false");
        if (_search.Text.Trim() is { Length: > 0 } search) args.Add("q=" + Uri.EscapeDataString(search));
        if (_kind.Text.Trim() is { Length: > 0 } kind) args.Add("kind=" + Uri.EscapeDataString(kind));
        if (_from.EditValue is DateTime from) args.Add("from=" + Uri.EscapeDataString(new DateTimeOffset(from.Date).ToString("O")));
        if (_to.EditValue is DateTime to) args.Add("until=" + Uri.EscapeDataString(new DateTimeOffset(to.Date.AddDays(1)).ToString("O")));
        var result = await Client.GetAsync<PageResult<NoticeRow>>("/notifications?" + string.Join('&', args));
        if (IsDisposed) return;
        if (filter != _mode.SelectedIndex) { _page = 1; await LoadPageAsync(); return; }
        _total = result.Total;
        _grid.DataSource = result.Items.Select(n => new DisplayRow(n.Id, n.Title, KindLabel(n.Kind),
            Level(n.Level), n.CreatedAt.ToLocalTime(), n.ReadAt is null ? "Okunmadı" : "Okundu", n.Body)).ToArray();
        Preview();
        _status.Text = _total == 0 ? "Bildirim bulunamadı." : $"Sayfa {_page} · {_total} bildirim";
    }

    private void Preview()
    {
        var selected = _view.GetFocusedRow() as DisplayRow;
        _detailTitle.Text = selected?.Title ?? "Bildirim seçin";
        _detailBody.Text = selected is null ? "" : $"{selected.Level}  ·  {selected.Read}\n{selected.Created:dd.MM.yyyy HH:mm}\n\n{selected.Body}";
        CrimsonTheme.SetTone(_detailTitle, selected is null ? Tone.Neutral : CrimsonTheme.StatusTone(selected.Level));
    }

    private async Task OpenAsync()
    {
        if (_view.GetFocusedRow() is not DisplayRow row) return;
        var detail = await Client.GetAsync<NoticeDocument>($"/notifications/{row.Id}/target");
        using var editor = new StaffEditor("Bildirim Detayları");
        StaffUi.Heading(editor.Fields, detail.Title);
        editor.Fields.Add(new LabelControl { Text = detail.Summary, AutoSizeMode = LabelAutoSizeMode.Vertical });
        if (detail.Path is null)
        {
            editor.Confirm(DialogOwner);
            return;
        }
        editor.Fields.Add(new LabelControl { Text = "Tamam: ilgili kaydı aç.", AutoSizeMode = LabelAutoSizeMode.Vertical });
        if (!editor.Confirm(DialogOwner)) return;
        // Existing endpoints enforce the current document policy independently from the notification permission.
        var path = detail.Path;
        if (path.StartsWith("/stock-requests/", StringComparison.Ordinal))
        {
            var doc = await Client.GetAsync<StockRequestDetail>(path);
            StaffUi.Note(this, $"{doc.Request.Number}\n{doc.Request.Source} → {doc.Request.Destination}\n" +
                string.Join('\n', doc.Items.Select(x => $"{x.Sku} · İstenen {x.Requested} · Teslim {x.Received}")));
        }
        else if (path.StartsWith("/purchase-orders/", StringComparison.Ordinal))
        {
            var doc = await Client.GetAsync<PurchaseOrderDetail>(path);
            using var form = new PurchaseUi.PurchaseDetailForm(doc with { Actions = [] });
            form.ShowDialog(DialogOwner);
        }
        else if (path.StartsWith("/sales/requests/", StringComparison.Ordinal))
        {
            var doc = await Client.GetAsync<SaleRequestDetail>(path);
            using var form = new SalesUi.SaleRequestForm(doc with { Actions = [] });
            form.ShowDialog(DialogOwner);
        }
        else if (path.StartsWith("/sales/returns/", StringComparison.Ordinal))
        {
            var doc = await Client.GetAsync<SaleReturnDetail>(path);
            using var form = new SalesUi.SaleReturnReviewForm(doc with { Actions = [] });
            form.ShowDialog(DialogOwner);
        }
        else if (path.StartsWith("/inventory/", StringComparison.Ordinal))
        {
            var doc = await Client.GetAsync<StockRow>(path);
            StaffUi.Note(this, $"{doc.Sku} · {doc.Product}\n{doc.Location} · Mevcut {doc.OnHand}, Rezerve {doc.Reserved}, Kullanılabilir {doc.Available}");
        }
        else if (path.StartsWith("/staff/requests/", StringComparison.Ordinal) &&
                 int.TryParse(path.AsSpan("/staff/requests/".Length), out var target))
        {
            var profile = await Client.GetAsync<StaffProfile>("/me");
            using var requests = new StaffManagementForm(Client, profile, target);
            requests.ShowDialog(DialogOwner);
        }
    }

    private async Task MarkAsync(int? id)
    {
        await Client.SendAsync(HttpMethod.Post, id is int row ? $"/notifications/{row}/read" : "/notifications/read-all", new { });
        _changed?.Invoke();
        await LoadPageAsync();
    }

    private SimpleButton Button(Control panel, string title, Func<Task> action)
    {
        var button = StaffUi.Button(title, primary: title == "Bildirim Detayları");
        panel.Controls.Add(button);
        button.Click += async (_, _) => await RunAsync(action);
        return button;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        _buttons.Enabled = _top.Enabled = false;
        _status.Text = "Yükleniyor…";
        try
        {
            await action();
            if (!IsDisposed && _status.Text == "Yükleniyor…") _status.Text = $"{_total} bildirim";
        }
        catch (Exception e) { if (!IsDisposed) { _status.Text = "Bildirimler alınamadı."; StaffUi.Error(this, e); } }
        finally { _busy = false; if (!IsDisposed) _buttons.Enabled = _top.Enabled = true; }
    }

    private static string KindLabel(string kind) => kind.Split('-')[0] switch
    {
        "inventory" => "Stok", "transfer" => "Transfer", "purchase" => "Satın Alma", "sales" => "Satış / İade", _ => "Personel"
    };
    private static string Level(NoticeLevel level) => level switch
    {
        NoticeLevel.Success => "Başarılı", NoticeLevel.Warning => "Uyarı", NoticeLevel.Critical => "Kritik",
        NoticeLevel.ActionRequired => "İşlem Bekliyor", _ => "Bilgi"
    };
    private sealed record DisplayRow(int Id, string Title, string Kind, string Level, DateTimeOffset Created, string Read, string Body);
}
