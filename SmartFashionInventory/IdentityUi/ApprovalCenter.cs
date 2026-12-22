using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.IdentityUi;

internal sealed class ApprovalCenter : CrimsonForm
{
    private readonly StaffApiClient _client;
    private readonly XtraTabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly GridControl _grid = new() { Dock = DockStyle.Fill, AccessibleName = "İşlem geçmişi" };
    private readonly GridView _view = new();
    private readonly TextEdit _search = new() { AccessibleName = "İşlem ara", Width = 210 };
    private readonly ComboBoxEdit _kind = StaffUi.ChoiceEditor("İşlem türü");
    private readonly DateEdit _from = DesktopLayout.DateInput("Talep başlangıcı", true);
    private readonly DateEdit _to = DesktopLayout.DateInput("Talep bitişi", true);
    private readonly LabelControl _status = CrimsonTheme.Label("");
    private readonly SimpleButton _next = StaffUi.Button("Sonraki");
    private readonly SimpleButton _back = StaffUi.Button("Önceki");
    private readonly SimpleButton _details = StaffUi.Button("Detayları Görüntüle", true);
    private int _page = 1;
    private int _generation;

    internal ApprovalCenter(StaffApiClient client)
    {
        _client = client;
        Text = "Onay Merkezi";
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var i in new[] { 0, 1, 2, 3 })
            layout.RowStyles.Add(i == 1 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);
        var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        DesktopLayout.StyleToolbar(filters);
        _search.Properties.MaxLength = 80;
        _search.Properties.NullValuePrompt = "İşlem no, kişi veya konum";
        _kind.Width = 180;
        StaffUi.Fill(_kind, new[] { "Tüm işlem türleri" }.Concat(ApprovalLabels.Kinds));
        _kind.SelectedIndex = 0;
        _from.EditValue = _to.EditValue = null;
        _from.Properties.NullText = "Başlangıç";
        _to.Properties.NullText = "Bitiş";
        var apply = StaffUi.Button("Filtrele", true);
        var clear = StaffUi.Button("Temizle");
        filters.Controls.AddRange([_search, _kind, _from, _to, apply, clear]);
        layout.Controls.Add(filters, 0, 0);
        foreach (var name in ApprovalLabels.States.Append("Tüm"))
            _tabs.TabPages.Add(new XtraTabPage { Text = name + " İşlemler" });
        layout.Controls.Add(_tabs, 0, 1);
        Studio.Pair(layout,_tabs,1,Studio.Inspector(_grid,_view,"Başvuru ayrıntıları","approval",Details));
        _grid.MainView = _view;
        _grid.ViewCollection.Add(_view);
        _view.OptionsBehavior.Editable = false;
        _view.OptionsView.ShowGroupPanel = false;
        _view.OptionsView.ColumnAutoWidth = false;
        _view.OptionsBehavior.AutoPopulateColumns = false;
        foreach (var (key, title, width) in new[] { ("Number","İşlem No",160), ("Kind","İşlem Türü",135),
            ("Applicant","Talep Eden",165), ("Status","Durum",100), ("Location","Konum",130), ("Requested","Talep Tarihi",138),
            ("Decided","Karar Tarihi",138), ("Reviewer","Yetkili",160), ("Role","Görev",155), ("Reason","Karar açıklaması",230) })
        {
            var col = _view.Columns.AddVisible(key, title);
            col.Width = width;
            if (key is "Requested" or "Decided")
            {
                col.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                col.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
            }
        }
        var commands = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        commands.Controls.AddRange([_details, _back, _next]);
        layout.Controls.Add(commands, 0, 2);
        _status.Dock = DockStyle.Fill;
        layout.Controls.Add(_status, 0, 3);
        apply.Click += async (_, _) => await LoadAsync(1);
        clear.Click += async (_, _) =>
        {
            _kind.SelectedIndex = 0;
            _search.Text = "";
            _from.EditValue = _to.EditValue = null;
            await LoadAsync(1);
        };
        _search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; apply.PerformClick(); } };
        _back.Click += async (_, _) => await LoadAsync(_page - 1);
        _next.Click += async (_, _) => await LoadAsync(_page + 1);
        _details.Click += (_, _) => Details();
        _view.DoubleClick += (_, _) => Details();
        _tabs.SelectedPageChanged += async (_, _) => { if (Visible) await LoadAsync(1); };
        VisibleChanged += async (_, _) =>
        {
            if (Visible && IsHandleCreated) await LoadAsync(1);
            else _generation++;
        };
    }

    private async Task LoadAsync(int page)
    {
        if (_tabs.SelectedTabPage is not { } tab) return;
        var generation = ++_generation;
        tab.Controls.Add(_grid);
        _next.Enabled = _back.Enabled = _details.Enabled = false;
        _grid.DataSource = null;
        _status.Text = "Kayıtlar hazırlanıyor…";
        var query = $"?page={page}&search={Uri.EscapeDataString(_search.Text.Trim())}";
        if (_tabs.SelectedTabPageIndex < 3) query += "&state=" + _tabs.SelectedTabPageIndex;
        if (_kind.SelectedIndex > 0) query += "&kind=" + (_kind.SelectedIndex - 1);
        if (_from.EditValue is DateTime from) query += $"&from={from:yyyy-MM-dd}";
        if (_to.EditValue is DateTime to) query += $"&to={to:yyyy-MM-dd}";
        try
        {
            var result = await _client.GetAsync<PageResult<ApprovalRow>>("/staff/approvals" + query);
            if (IsDisposed || generation != _generation) return;
            _page = page;
            _grid.DataSource = result.Items.Select(r => r with { Requested = r.Requested.ToLocalTime(), Decided = r.Decided?.ToLocalTime() }).ToArray();
            _details.Enabled = result.Items.Length > 0;
            _back.Enabled = page > 1;
            _next.Enabled = page * result.PageSize < result.Total;
            _status.Text = result.Total == 0 ? "Bu filtrelere uygun kayıt bulunamadı." :
                $"{result.Total} işlem   ·   Sayfa {page}   ·   Kararlar ilgili işlem ekranında verilir.";
        }
        catch (Exception e) { if (!IsDisposed && generation == _generation) _status.Text = StaffUi.ErrorMessage(e); }
    }

    private void Details()
    {
        if (_view.GetFocusedRow() is not ApprovalRow row) return;
        var role = row.Kind == ApprovalLabels.Kinds[0] ? "Talep edilen görev" : "Güncel görev";
        StaffUi.Note(DialogOwner, $"{row.Kind}   ·   {row.Number}\n{row.Status}\n\nTalep eden: {row.Applicant}\n{role}: {row.Role}" +
            $"\nKonum: {row.Location}\nTalep tarihi: {row.Requested:dd.MM.yyyy HH:mm}\nKarar tarihi: {row.Decided?.ToString("dd.MM.yyyy HH:mm") ?? "—"}" +
            $"\nYetkili: {row.Reviewer ?? "—"}\nKarar açıklaması: {row.Reason ?? "—"}");
    }
}
