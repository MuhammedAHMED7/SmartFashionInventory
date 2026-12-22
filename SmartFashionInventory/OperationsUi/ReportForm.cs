using System.Globalization;
using System.IO;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;
using DevExpress.XtraTab;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.OperationsUi;

internal sealed class ReportForm : CrimsonForm
{
    private readonly StaffApiClient? _client;
    private readonly GridControl _grid = new() { Dock = DockStyle.Fill };
    private readonly GridView _rows = new();
    private readonly Panel _overview = new() {Dock=DockStyle.Top,Height=0,Visible=false};
    private readonly XtraTabControl _view = new() { Dock = DockStyle.Fill, AccessibleName = "Rapor görünümü" };
    private readonly XtraTabPage _dataTab = new() { Text = "Rapor Verileri" };
    private readonly XtraTabPage _chartTab = new() { Text = "Grafik", PageVisible = false };
    private SimpleButton? _draw;
    private readonly FlowLayoutPanel _filters = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
    private readonly FlowLayoutPanel _actions = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
    private readonly LabelControl _status = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly ComboBoxEdit _name = Combo("Rapor");
    private readonly ComboBoxEdit _location = Combo("Konum");
    private readonly ComboBoxEdit _department = Combo("Bölüm");
    private readonly ComboBoxEdit _category = Combo("Kategori");
    private readonly ComboBoxEdit _supplier = Combo("Tedarikçi");
    private readonly ComboBoxEdit _employee = Combo("Çalışan");
    private readonly ComboBoxEdit _state = Combo("İşlem durumu");
    private readonly TextEdit _product = new() { AccessibleName = "Ürün No", Width = 90 };
    private readonly TextEdit _sku = new() { AccessibleName = "Ürün SKU", Width = 110 };
    private readonly DateEdit _from = DesktopLayout.DateInput("Başlangıç tarihi");
    private readonly DateEdit _to = DesktopLayout.DateInput("Bitiş tarihi");
    private ReportType[] _types = [];
    private ReportOptions? _options;
    private bool _busy;
    private int _page = 1;
    private int _total;

    public ReportForm()
    {
        Text = "Raporlar";
        ClientSize = new Size(1120, 670);
        MinimumSize = new Size(760, 470);
        StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        DesktopLayout.StyleToolbar(_filters);
        layout.Controls.Add(_filters, 0, 0);
        _dataTab.Controls.Add(_grid);
        _dataTab.Controls.Add(_overview);
        void FitOverview()
        {
            bool roomy=_dataTab.Height>CrimsonTheme.Pixels(this,286) && _dataTab.Width>CrimsonTheme.Pixels(this,710);
            _overview.Visible=roomy && _overview.Controls.Count!=0;
            _overview.Height=Math.Min(CrimsonTheme.Pixels(this,230),_dataTab.Height/2);
        }
        _dataTab.Resize+=(_,_)=>FitOverview();
        _overview.ControlAdded+=(_,_)=>FitOverview();
        _view.TabPages.AddRange([_dataTab, _chartTab]);
        layout.Controls.Add(_view, 0, 1);
        layout.Controls.Add(_actions, 0, 2);
        layout.Controls.Add(_status, 0, 3);
        Controls.Add(layout);
    }

    internal ReportForm(StaffApiClient client) : this()
    {
        _client = client;
        _from.DateTime = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        _to.DateTime = DateTime.Today;
        _product.Properties.NullValuePrompt = "Ürün No";
        _sku.Properties.NullValuePrompt = "Ürün SKU";
        _filters.Controls.AddRange([_name, _from, _to, _location]);
        _filters.Controls.AddRange([_department, _product, _sku, _category, _supplier, _employee, _state]);
        Button(_filters, "Uygula", async () => { _page = 1; await LoadAsync(); });
        Button(_actions, "Önceki", async () => { if (_page > 1) { _page--; await LoadAsync(); } });
        Button(_actions, "Sonraki", async () => { if (_page * 50 < _total) { _page++; await LoadAsync(); } });
        _draw = Button(_actions, "Grafiği Aç", ChartAsync);
        CrimsonTheme.WithButton(_draw, icon: "reports");
        Button(_actions, "CSV", () => ExportAsync("csv"));
        Button(_actions, "Excel", () => ExportAsync("xlsx"));
        Button(_actions, "PDF", () => ExportAsync("pdf"));
        _grid.MainView = _rows;
        _grid.ViewCollection.Add(_rows);
        _rows.OptionsView.ShowGroupPanel = false;
        _rows.OptionsBehavior.Editable = false;
        _rows.OptionsView.ColumnAutoWidth = false;
        _name.SelectedIndexChanged += async (_, _) => await RunAsync(async () =>
        {
            FillStates();
            _page = 1;
            await LoadAsync();
        });
        Shown += async (_, _) => await RunAsync(async () =>
        {
            _options = await Client.GetAsync<ReportOptions>("/reports/options");
            _types = _options.Reports;
            Pick(_location, "Tüm konumlar", _options.Locations.Select(x => x.Name));
            Pick(_department, "Tüm bölümler", _options.Departments.Select(x => x.Name));
            Pick(_category, "Tüm kategoriler", _options.Categories.Select(x => x.Name));
            Pick(_supplier, "Tüm tedarikçiler", _options.Suppliers.Select(x => x.Name));
            Pick(_employee, "Tüm çalışanlar", _options.Employees.Select(x => x.Name));
            _supplier.Visible = _options.Suppliers.Length > 0;
            _employee.Visible = _options.Employees.Length > 0;
            Pick(_name, "Rapor seçin", _types.Select(x => x.Label));
            if (_types.Length > 0) _name.SelectedIndex = 1;
            FillStates();
            await LoadAsync();
            try
            {
                var overview=await Client.GetAsync<WorkspaceOverview>("/reports/overview");
                if(IsDisposed)return;
                bool sales=overview.Week is {Length:>1};
                bool stocks=overview.Categories is {Length:>1};
                if(!sales && !stocks)return;
                var columns=sales&&stocks?Studio.Line(60,40):Studio.Line(100);
                void Plot(string code,string title,TrendPoint[] points,int column)
                {
                    var section=new HomeSection(title){Dock=DockStyle.Fill};
                    section.Body.Controls.Add(OperationsChart.Create(new ReportType(code,title,false),points));
                    columns.Controls.Add(section,column,0);
                }
                if(sales)Plot("sales-daily","Satış adedi  ·  Son 7 gün",overview.Week,0);
                if(stocks)Plot("stock-by-location","Kategoriye göre stok",overview.Categories,sales?1:0);
                _overview.Controls.Add(columns);
            }
            catch(Exception error) when(error is StaffApiException or System.Net.Http.HttpRequestException or OperationCanceledException)
            {
                // A failed general summary does not invalidate the selected report.
            }
        });
    }

    private StaffApiClient Client => _client!;
    private ReportType? Kind => _name.SelectedIndex > 0 && _name.SelectedIndex <= _types.Length ? _types[_name.SelectedIndex - 1] : null;
    private string Filters(bool export = false)
    {
        var culture = CultureInfo.InvariantCulture;
        var fields = new List<string> { "from=" + _from.DateTime.ToString("yyyy-MM-dd", culture), "to=" + _to.DateTime.ToString("yyyy-MM-dd", culture) };
        if (!export) fields.Add("page=" + _page.ToString(culture));
        if (_options is { } choices)
        {
            Add("locationId", _location, choices.Locations.Select(x => x.Id).ToArray());
            Add("departmentId", _department, choices.Departments.Select(x => x.Id).ToArray());
            Add("categoryId", _category, choices.Categories.Select(x => x.Id).ToArray());
            Add("supplierId", _supplier, choices.Suppliers.Select(x => x.Id).ToArray());
            Add("employeeId", _employee, choices.Employees.Select(x => x.Id).ToArray());
            if (_state.SelectedIndex > 0) fields.Add("state=" + StateCode(_state.SelectedIndex));
            if (_product.Text.Trim() is { Length: > 0 } product)
            {
                if (!int.TryParse(product, NumberStyles.None, culture, out var id) || id < 1)
                    throw new ArgumentException("Geçerli bir ürün numarası girin.");
                fields.Add("productId=" + id.ToString(culture));
            }
            if (_sku.Text.Trim() is { Length: > 0 } text) fields.Add("sku=" + Uri.EscapeDataString(text));
        }
        return string.Join('&', fields);
        void Add(string key, ComboBoxEdit editor, int[] ids)
        {
            if (editor.SelectedIndex > 0 && editor.SelectedIndex <= ids.Length) fields.Add($"{key}={ids[editor.SelectedIndex - 1]}");
        }
    }

    private async Task LoadAsync()
    {
        _view.SelectedTabPage = _dataTab;
        _chartTab.PageVisible = false;
        if (Kind is not { } kind) { _status.Text = "Uygun rapor bulunamadı."; return; }
        var data = await Client.GetAsync<ReportPage>("/reports/" + kind.Code + "?" + Filters());
        _total = data.Total;
        FillGrid(_grid, _rows, data);
        _status.Text = _total == 0 ? "Sonuç bulunamadı." : $"Sayfa {_page} · {_total} satır";
    }

    private async Task ChartAsync()
    {
        if (Kind is not { } kind || !SupportsChart(kind.Code)) return;
        var values = await Client.GetAsync<TrendPoint[]>("/reports/" + kind.Code + "/trend?" + Filters());
        foreach (Control child in _chartTab.Controls.Cast<Control>().ToArray()) child.Dispose();
        var chart = OperationsChart.Create(kind, values);
        chart.Dock = DockStyle.Fill;
        _chartTab.Controls.Add(chart);
        _chartTab.PageVisible = true;
        _view.SelectedTabPage = _chartTab;
    }

    private async Task ExportAsync(string format)
    {
        if (Kind is not { } kind) return;
        var path = $"/reports/{kind.Code}/export?format={format}&" + Filters(true);
        using var save = new SaveFileDialog { FileName = $"{kind.Code}.{format}", Filter = $"{format.ToUpperInvariant()}|*.{format}" };
        if (save.ShowDialog(DialogOwner) != DialogResult.OK) return;
        if (format == "pdf")
        {
            var page = await Client.GetAsync<ReportPage>(path);
            using var output = File.Create(save.FileName);
            ExportPdf(page, kind.Label, output);
        }
        else
        {
            var content = await Client.DownloadReportAsync(path);
            await File.WriteAllBytesAsync(save.FileName, content);
        }
        _status.Text = "Rapor kaydedildi · En fazla 1000 satır.";
    }

    internal static void ExportPdf(ReportPage page, string title, Stream output)
    {
        using var exportGrid = new GridControl { BindingContext = new BindingContext() };
        using var rows = new GridView(exportGrid);
        exportGrid.MainView = rows;
        exportGrid.ViewCollection.Add(rows);
        FillGrid(exportGrid, rows, page, compact: page.PageSize == 25);
        exportGrid.ForceInitialize();
        rows.OptionsPrint.AutoWidth = true;
        using var print = new PrintingSystem();
        using var link = new PrintableComponentLink(print) { Component = exportGrid, Landscape = true };
        using var logo = page.Brand is { } brand ? DesktopAppearance.OpenRemoteLogo(brand.Logo) : DesktopAppearance.Current.OpenLogo();
        link.CreateReportHeaderArea += (_, e) =>
        {
            var inset = logo is null ? 0 : 48;
            if (logo is not null) e.Graph.DrawImage(logo, new RectangleF(0, 0, 40, 40), BorderSide.None, Color.Transparent);
            e.Graph.DrawString((page.Brand?.Name ?? DesktopAppearance.Current.StoreName) + "\n" + title + (page.Truncated ? $" · İlk {page.PageSize} satır" : ""),
                Color.Black, new RectangleF(inset, 0, e.Graph.ClientPageSize.Width - inset, 48), BorderSide.None);
        };
        link.CreateDocument();
        link.ExportToPdf(output);
    }

    internal static void FillGrid(GridControl grid, GridView view, ReportPage data, bool compact = false)
    {
        view.OptionsBehavior.AutoPopulateColumns = false;
        view.Columns.Clear();
        foreach (var (field, label) in new (string, string)[]
        {
            ("At","Tarih"), ("Reference","Belge"), ("Name","Ad"), ("Sku","SKU"), ("Location","Konum"),
            ("Status","Durum"), ("Quantity","Miktar"), ("Reserved","Rezerve"), ("Available","Kullanılabilir")
        })
        {
            if (compact && !data.Rows.Any(row => field switch
                {
                    "At" => row.At.HasValue, "Reference" => row.Reference is not null, "Name" => row.Name is not null,
                    "Sku" => row.Sku is not null, "Location" => row.Location is not null, "Status" => row.Status is not null,
                    "Reserved" => row.Available.HasValue, "Available" => row.Available.HasValue, _ => true
                })) continue;
            view.Columns.AddVisible(field, label).Width = field switch
            {
                "Name" => 180,
                "At" when compact => 130,
                "Status" when compact && data.Rows.Any(row => row.Status?.Length > 16) => 180,
                _ => 100
            };
        }
        if (data.Financial)
        {
            if (!compact || data.Rows.Any(row => row.GrossKurus.HasValue))
                view.Columns.AddVisible("Gross", "Satış / Alım (TRY)").Width = 125;
            if (!compact || data.Rows.Any(row => row.ReturnedKurus.HasValue))
                view.Columns.AddVisible("Returned", "İade (TRY)").Width = 120;
            if (!compact || data.Rows.Any(row => row.NetKurus.HasValue))
                view.Columns.AddVisible("Net", "Net (TRY)").Width = 120;
        }
        grid.DataSource = data.Rows.Select(x => new
        {
            At = x.At?.ToLocalTime().ToString("dd.MM.yyyy HH:mm"), x.Reference, x.Name, x.Sku, x.Location, x.Status,
            x.Quantity, x.Reserved, x.Available, Gross = Money(x.GrossKurus), Returned = Money(x.ReturnedKurus), Net = Money(x.NetKurus)
        }).ToArray();
        static string? Money(long? cents) => cents.HasValue ? $"{cents.Value / 100m:N2}" : null;
    }

    private void FillStates()
    {
        var kind = Kind?.Code ?? "";
        var states = kind.Contains("purchase", StringComparison.Ordinal)
            ? new[] { "Taslak", "Onay Bekliyor", "Onaylandı", "Reddedildi", "Sipariş Verildi", "Kısmen Teslim Alındı", "Tamamlandı", "İptal Edildi" }
            : kind is "transfers" or "pending-transfers" or "shipments" or "deliveries" or "transfer-differences" or "in-transit"
                ? ["Taslak", "Onay Bekliyor", "Onaylandı", "Kısmen Onaylandı", "Reddedildi", "Hazırlanıyor", "Kısmen Sevk Edildi", "Yolda", "Kısmen Teslim Alındı", "Tamamlandı", "İptal Edildi"]
                : kind == "returns" ? ["Satılabilir", "Hasarlı"] : kind == "stock" ? ["Normal", "Kritik"] : [];
        Pick(_state, "Tüm durumlar", states);
        _state.Visible = states.Length > 0;
        if (_draw is not null) _draw.Enabled = SupportsChart(kind);
    }

    private int StateCode(int index) => Kind?.Code == "stock" ? index - 1 : index;
    private static bool SupportsChart(string code) => code is "stock-by-location" or "purchase-trend" or "return-trend" or
        "sales-daily" or "sales-weekly" or "sales-monthly" or "sales-by-product" or "sales-by-location" or "sales-by-category" or "net-sales";
    private SimpleButton Button(Control panel, string title, Func<Task> action)
    {
        var button = StaffUi.Button(title, primary: title == "Uygula");
        panel.Controls.Add(button);
        button.Click += async (_, _) => await RunAsync(action);
        return button;
    }
    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        var previous = _status.Text;
        _status.Text = "Yükleniyor…";
        _filters.Enabled = _actions.Enabled = false;
        try { await action(); }
        catch (Exception error)
        {
            if (!IsDisposed) DesktopLayout.Status(_status, error is ArgumentException ? error.Message : StaffUi.ErrorMessage(error), Tone.Danger);
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                _filters.Enabled = _actions.Enabled = true;
                if (_status.Text == "Yükleniyor…") _status.Text = previous;
            }
        }
    }
    private static ComboBoxEdit Combo(string label) => StockRequestsForm.Choice(label);
    private static void Pick(ComboBoxEdit editor, string initial, IEnumerable<string> values)
    {
        StaffUi.Fill(editor, new[] { initial }.Concat(values));
        editor.SelectedIndex = 0;
    }
}
