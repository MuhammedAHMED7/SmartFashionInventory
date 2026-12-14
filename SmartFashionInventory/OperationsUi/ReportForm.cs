using System.Globalization;
using System.IO;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

namespace SmartFashionInventory.OperationsUi;

internal sealed class ReportForm : XtraForm
{
    private readonly StaffApiClient? _client;
    private readonly bool _dashboard;
    private readonly GridControl _grid = new() { Dock = DockStyle.Fill };
    private readonly GridView _rows = new();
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
    private readonly DateTimePicker _from = DateInput("Başlangıç tarihi");
    private readonly DateTimePicker _to = DateInput("Bitiş tarihi");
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
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(_filters, 0, 0);
        layout.Controls.Add(_grid, 0, 1);
        layout.Controls.Add(_actions, 0, 2);
        layout.Controls.Add(_status, 0, 3);
        Controls.Add(layout);
    }

    internal ReportForm(StaffApiClient client, bool dashboard = false) : this()
    {
        _client = client;
        _dashboard = dashboard;
        if (dashboard) Text = "Gösterge Paneli";
        _from.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        _to.Value = DateTime.Today;
        _product.Properties.NullValuePrompt = "Ürün No";
        _sku.Properties.NullValuePrompt = "Ürün SKU";
        _filters.Controls.AddRange([_name, _from, _to, _location]);
        if (!dashboard) _filters.Controls.AddRange([_department, _product, _sku, _category, _supplier, _employee, _state]);
        Button(_filters, "Uygula", async () => { _page = 1; await LoadAsync(); });
        if (!dashboard)
        {
            Button(_actions, "Önceki", async () => { if (_page > 1) { _page--; await LoadAsync(); } });
            Button(_actions, "Sonraki", async () => { if (_page * 50 < _total) { _page++; await LoadAsync(); } });
            Button(_actions, "CSV", () => ExportAsync("csv"));
            Button(_actions, "Excel", () => ExportAsync("xlsx"));
            Button(_actions, "PDF", () => ExportAsync("pdf"));
        }
        Button(_actions, "Grafik", ChartAsync);
        _grid.MainView = _rows;
        _grid.ViewCollection.Add(_rows);
        _rows.OptionsView.ShowGroupPanel = false;
        _rows.OptionsBehavior.Editable = false;
        _rows.OptionsView.ColumnAutoWidth = false;
        _name.SelectedIndexChanged += async (_, _) => await RunAsync(async () =>
        {
            FillStates();
            _page = 1;
            if (!_dashboard) await LoadAsync();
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
            if (!_dashboard)
            {
                Pick(_name, "Rapor seçin", _types.Select(x => x.Label));
                if (_types.Length > 0) _name.SelectedIndex = 1;
                FillStates();
            }
            await LoadAsync();
        });
    }

    private StaffApiClient Client => _client!;
    private ReportType? Kind => _name.SelectedIndex > 0 && _name.SelectedIndex <= _types.Length ? _types[_name.SelectedIndex - 1] : null;
    private string Filters(bool export = false)
    {
        var culture = CultureInfo.InvariantCulture;
        var fields = new List<string> { "from=" + _from.Value.ToString("yyyy-MM-dd", culture), "to=" + _to.Value.ToString("yyyy-MM-dd", culture) };
        if (!export) fields.Add("page=" + _page.ToString(culture));
        if (_options is { } choices)
        {
            Add("locationId", _location, choices.Locations.Select(x => x.Id).ToArray());
            if (!_dashboard)
            {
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
        }
        return string.Join('&', fields);
        void Add(string key, ComboBoxEdit editor, int[] ids)
        {
            if (editor.SelectedIndex > 0 && editor.SelectedIndex <= ids.Length) fields.Add($"{key}={ids[editor.SelectedIndex - 1]}");
        }
    }

    private async Task LoadAsync()
    {
        if (_dashboard)
        {
            var result = await Client.GetAsync<OperationsDashboard>("/reports/dashboard?" + Filters());
            var previous = Kind?.Code;
            _types = result.Charts;
            Pick(_name, "Grafik seçin", _types.Select(x => x.Label));
            _name.SelectedIndex = Math.Max(0, Array.FindIndex(_types, x => x.Code == previous) + 1);
            _rows.Columns.Clear();
            Column("Label", "Gösterge", 260);
            Column("Value", "Değer", 175);
            _grid.DataSource = result.Metrics.Select(x => new
            {
                x.Label, Value = x.Money ? $"{x.Value / 100m:N2} TL" : $"{x.Value:N0}"
            }).ToArray();
            _status.Text = result.Metrics.Length == 0 ? "Veri bulunamadı." : "Göstergeler güncel.";
            return;
        }
        if (Kind is not { } kind) { _status.Text = "Uygun rapor bulunamadı."; return; }
        var data = await Client.GetAsync<ReportPage>("/reports/" + kind.Code + "?" + Filters());
        _total = data.Total;
        FillGrid(_grid, _rows, data);
        _status.Text = _total == 0 ? "Sonuç bulunamadı." : $"Sayfa {_page} · {_total} satır";
    }

    private async Task ChartAsync()
    {
        if (Kind is not { } kind) { StaffUi.Note(this, "Grafik için rapor seçin."); return; }
        var values = await Client.GetAsync<TrendPoint[]>("/reports/" + kind.Code + "/trend?" + Filters());
        using var popup = new XtraForm { Text = kind.Label, ClientSize = new Size(900, 500), StartPosition = FormStartPosition.CenterParent };
        if (values.Length == 0)
            popup.Controls.Add(new LabelControl { Text = "Grafik için veri bulunamadı.", Dock = DockStyle.Top });
        else
        {
            var chart = new ChartControl { Dock = DockStyle.Fill, AccessibleName = kind.Label };
            var series = new Series(kind.Financial ? "TRY" : "Adet", ViewType.Bar);
            foreach (var value in values.Reverse())
                series.Points.Add(new SeriesPoint(value.Label, kind.Financial ? (double)(value.Value / 100m) : value.Value));
            chart.Series.Add(series);
            popup.Controls.Add(chart);
        }
        popup.ShowDialog(this);
    }

    private async Task ExportAsync(string format)
    {
        if (Kind is not { } kind) return;
        var path = $"/reports/{kind.Code}/export?format={format}&" + Filters(true);
        using var save = new SaveFileDialog { FileName = $"{kind.Code}.{format}", Filter = $"{format.ToUpperInvariant()}|*.{format}" };
        if (save.ShowDialog(this) != DialogResult.OK) return;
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
        FillGrid(exportGrid, rows, page);
        exportGrid.ForceInitialize();
        rows.OptionsPrint.AutoWidth = true;
        using var print = new PrintingSystem();
        using var link = new PrintableComponentLink(print) { Component = exportGrid, Landscape = true };
        link.CreateReportHeaderArea += (_, e) => e.Graph.DrawString(title + (page.Truncated ? " · İlk 1000 satır" : ""),
            Color.Black, new RectangleF(0, 0, e.Graph.ClientPageSize.Width, 42), BorderSide.None);
        link.CreateDocument();
        link.ExportToPdf(output);
    }

    private static void FillGrid(GridControl grid, GridView view, ReportPage data)
    {
        view.Columns.Clear();
        foreach (var (field, label) in new (string, string)[]
        {
            ("At","Tarih"), ("Reference","Belge"), ("Name","Ad"), ("Sku","SKU"), ("Location","Konum"),
            ("Status","Durum"), ("Quantity","Miktar"), ("Reserved","Rezerve"), ("Available","Kullanılabilir")
        }) view.Columns.AddVisible(field, label).Width = field == "Name" ? 180 : 100;
        if (data.Financial)
        {
            view.Columns.AddVisible("Gross", "Satış / Alım (TRY)").Width = 125;
            view.Columns.AddVisible("Returned", "İade (TRY)").Width = 120;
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
    }

    private int StateCode(int index) => Kind?.Code == "stock" ? index - 1 : index;
    private void Column(string field, string caption, int width) => _rows.Columns.AddVisible(field, caption).Width = width;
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
        catch (Exception error) { if (!IsDisposed) { _status.Text = "Rapor alınamadı."; StaffUi.Error(this, error); } }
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
    private static DateTimePicker DateInput(string label) => new() { AccessibleName = label, Width = 111, Format = DateTimePickerFormat.Short };
    private static void Pick(ComboBoxEdit editor, string initial, IEnumerable<string> values)
    {
        StaffUi.Fill(editor, new[] { initial }.Concat(values));
        editor.SelectedIndex = 0;
    }
}
