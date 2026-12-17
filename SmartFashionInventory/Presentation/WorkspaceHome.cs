using System.Globalization;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.Presentation;

internal sealed class WorkspaceHome : Panel
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private readonly StaffApiClient _client;
    private readonly XtraScrollableControl _metricViewport = new() { Dock = DockStyle.Top, AutoScroll = true, Height = 0 };
    private readonly FlowLayoutPanel _cards = new() { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
    private readonly FlowLayoutPanel _shortcuts = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
    private readonly ComboBoxEdit _chartOptions = new() { AccessibleName = "Gösterge grafiği", Width = 212 };
    private readonly Panel _chartHost = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _status = CrimsonTheme.Label("", muted: true);
    private ReportType[] _charts = [];
    private bool _loading;
    private int _chartVersion;

    internal WorkspaceHome(StaffApiClient client, StaffProfile profile, string title, IEnumerable<(string Text, string Icon, Action Open)> actions)
    {
        _client = client;
        Dock = DockStyle.Fill;
        var dashboard = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(CrimsonTheme.Gutter),
            ColumnCount = 1, RowCount = 5 };
        dashboard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dashboard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dashboard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dashboard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dashboard.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var titleBlock = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        titleBlock.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        titleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleBlock.Controls.Add(new LabelControl { Text = title, Dock = DockStyle.Fill,
            Appearance = { Font = CrimsonTheme.Title } }, 0, 0);
        var detail = CrimsonTheme.Label(Focus(profile.Role.Code), CrimsonTheme.Body, muted: true);
        detail.Dock = DockStyle.Fill;
        titleBlock.Controls.Add(detail, 0, 1);
        dashboard.Controls.Add(titleBlock, 0, 0);
        foreach (var action in actions)
        {
            var button = StaffUi.Button(action.Text, primary: _shortcuts.Controls.Count == 0);
            CrimsonTheme.WithButton(button, primary: _shortcuts.Controls.Count == 0, icon: action.Icon);
            button.Click += (_, _) => action.Open();
            _shortcuts.Controls.Add(button);
        }
        dashboard.Controls.Add(_shortcuts, 0, 1);
        _metricViewport.Controls.Add(_cards);
        _metricViewport.SizeChanged += (_, _) => FitMetricRows();
        SizeChanged += (_, _) => FitMetricRows();
        dashboard.Controls.Add(_metricViewport, 0, 2);

        var card = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(CrimsonTheme.Gap * 2) };
        card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        CrimsonTheme.WithCard(card);
        var filters = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        var chartTitle = DesktopLayout.Section("Operasyon görünümü");
        chartTitle.AutoSizeMode = LabelAutoSizeMode.Default;
        chartTitle.Margin = new Padding(0, 9, 12, 4);
        filters.Controls.Add(chartTitle);
        _chartOptions.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _chartOptions.SelectedIndexChanged += async (_, _) => await LoadChartAsync();
        filters.Controls.Add(_chartOptions);
        var reload = StaffUi.Button("Yenile");
        CrimsonTheme.WithButton(reload, icon: "refresh");
        reload.Click += async (_, _) => await LoadAsync();
        filters.Controls.Add(reload);
        card.Controls.Add(filters, 0, 0);
        card.Controls.Add(_chartHost, 0, 1);
        dashboard.Controls.Add(card, 0, 3);
        dashboard.Controls.Add(_status, 0, 4);
        Controls.Add(dashboard);
    }

    internal async Task LoadAsync()
    {
        if (_loading || IsDisposed) return;
        _loading = true;
        DesktopLayout.Status(_status, "Göstergeler yükleniyor…", Tone.Info);
        try
        {
            var data = await _client.GetAsync<OperationsDashboard>("/reports/dashboard");
            if (IsDisposed) return;
            _cards.SuspendLayout();
            try
            {
                DisposeChildren(_cards);
                foreach (var metric in data.Metrics)
                    _cards.Controls.Add(MetricCard(metric));
            }
            finally
            {
                _cards.ResumeLayout();
                FitMetricRows();
            }
            var selected = _chartOptions.Text;
            _charts = data.Charts;
            StaffUi.Fill(_chartOptions, _charts.Select(x => x.Label));
            _chartOptions.Visible = _charts.Length > 0;
            var previous = Array.FindIndex(_charts, x => x.Label == selected);
            _chartOptions.SelectedIndex = _charts.Length == 0 ? -1 : Math.Max(0, previous);
            if (_charts.Length == 0) ReplaceChart(CrimsonTheme.Label("Bu çalışma alanında grafik bulunmuyor.", muted: true));
            DesktopLayout.Status(_status, data.Metrics.Length == 0 ? "Gösterge bulunamadı." : "Göstergeler güncel.",
                data.Metrics.Length == 0 ? Tone.Neutral : Tone.Success);
        }
        catch (Exception error) when (!IsDisposed) { DesktopLayout.Status(_status, StaffUi.ErrorMessage(error), Tone.Danger); }
        finally { _loading = false; }
    }

    private async Task LoadChartAsync()
    {
        var index = _chartOptions.SelectedIndex;
        var version = ++_chartVersion;
        if (index < 0 || index >= _charts.Length || IsDisposed) return;
        var kind = _charts[index];
        ReplaceChart(CrimsonTheme.Label("Grafik yükleniyor…", muted: true));
        try
        {
            var values = await _client.GetAsync<TrendPoint[]>("/reports/" + kind.Code + "/trend");
            if (!IsDisposed && version == _chartVersion) ReplaceChart(OperationsChart.Create(kind, values));
        }
        catch (Exception error) when (!IsDisposed)
        {
            if (version == _chartVersion) ReplaceChart(CrimsonTheme.Label(StaffUi.ErrorMessage(error), muted: true));
        }
    }

    private void ReplaceChart(Control control)
    {
        DisposeChildren(_chartHost);
        control.Dock = DockStyle.Fill;
        _chartHost.Controls.Add(control);
    }

    private static void DisposeChildren(Control panel)
    {
        foreach (Control child in panel.Controls.Cast<Control>().ToArray()) child.Dispose();
    }

    private void FitMetricRows()
    {
        if (_metricViewport.Width <= 0 || _cards.Controls.Count == 0) return;
        var tile = _cards.Controls[0];
        var across = Math.Max(1, (_metricViewport.ClientSize.Width - SystemInformation.VerticalScrollBarWidth) /
            (tile.Width + tile.Margin.Horizontal));
        var rows = Math.Min(Height < CrimsonTheme.Pixels(this, 495) ? 1 : 2, (_cards.Controls.Count + across - 1) / across);
        var height = rows * (tile.Height + tile.Margin.Vertical);
        if (_metricViewport.Height != height) _metricViewport.Height = height;
    }

    private Control MetricCard(ReportMetric metric)
    {
        var card = new TableLayoutPanel
        {
            Size = new Size(CrimsonTheme.Pixels(this, 186), CrimsonTheme.Pixels(this, 84)),
            Margin = new Padding(0, 3, CrimsonTheme.Gap, CrimsonTheme.Gap), Padding = new Padding(12, 8, 10, 4),
            ColumnCount = 1, RowCount = 2, AccessibleName = metric.Label
        };
        CrimsonTheme.WithCard(card);
        card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var value = metric.Money ? (metric.Value / 100m).ToString("N2", Turkish) + " ₺" : metric.Value.ToString("N0", Turkish);
        card.Controls.Add(CrimsonTheme.Label(metric.Label, CrimsonTheme.Caption, muted: true), 0, 0);
        card.Controls.Add(CrimsonTheme.Label(value, value.Length > 16 ? CrimsonTheme.Section : CrimsonTheme.Metric), 0, 1);
        return card;
    }

    private static string Focus(string role) => role switch
    {
        "manager" => "Mağaza performansı, stok ve yönetim kararları",
        "assistant-manager" => "Onay kuyrukları, öneriler ve devredilen görevler",
        "department-supervisor" => "Reyon stokları, sevkiyatlar ve teslimatlar",
        "salesperson" => "Ürün bulunabilirliği ve kasaya gönderilen satışlar",
        "cashier" => "Satış kuyruğu, fişler ve iadeler",
        "warehouse-supervisor" => "Depo rezervleri, sevkiyat ve mal kabul",
        _ => "Tedarikçiler, siparişler ve mal kabul"
    };
}

internal static class OperationsChart
{
    internal static Control Create(ReportType kind, TrendPoint[] values)
    {
        if (values.Length == 0) return CrimsonTheme.Label("Grafik için veri bulunamadı.", muted: true);
        var timeSeries = kind.Code is "net-sales" or "sales-daily" or "sales-weekly" or "sales-monthly" or "purchase-trend" or "return-trend";
        var chart = new ChartControl { Dock = DockStyle.Fill, AccessibleName = kind.Label, CrosshairEnabled = DevExpress.Utils.DefaultBoolean.True };
        var series = new Series(kind.Financial ? "TRY" : "Adet", timeSeries && values.Length >= 4 ? ViewType.Line : ViewType.Bar)
        {
            CrosshairLabelPattern = kind.Financial ? "{A}: {V:N2} ₺" : "{A}: {V:N0} adet"
        };
        var sorted = timeSeries ? values.Reverse() : values.AsEnumerable();
        foreach (var value in sorted)
            series.Points.Add(new SeriesPoint(value.Label, kind.Financial ? (double)(value.Value / 100m) : value.Value));
        chart.Series.Add(series);
        chart.Legend.Visibility = DevExpress.Utils.DefaultBoolean.False;
        if (chart.Diagram is XYDiagram diagram)
        {
            diagram.AxisY.Label.TextPattern = kind.Financial ? "{V:N0} ₺" : "{V:N0}";
            if (kind.Code is "stock-by-location" or "sales-by-location") diagram.AxisX.Label.Visible = false;
        }
        chart.AccessibleDescription = (kind.Financial ? "TRY" : "Adet") + " · " +
            string.Join("; ", values.Take(10).Select(point => $"{point.Label} {(kind.Financial ? (point.Value / 100m).ToString("N2") : point.Value.ToString("N0"))}"));
        CrimsonTheme.Refresh(chart);
        if (kind.Code is not ("stock-by-location" or "sales-by-location")) return chart;

        var names = new TableLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, ColumnCount = Math.Min(6, values.Length), Padding = new Padding(24, 0, 0, 0)
        };
        for (var index = 0; index < names.ColumnCount; index++)
            names.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / names.ColumnCount));
        for (var index = 0; index < values.Length; index++)
        {
            var label = CrimsonTheme.Label(values[index].Label, CrimsonTheme.Caption, muted: true);
            label.Dock = DockStyle.Fill;
            label.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            names.Controls.Add(label, index % names.ColumnCount, index / names.ColumnCount);
        }
        var frame = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, Dock = DockStyle.Fill, AccessibleName = "Konumlara göre grafik" };
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        frame.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        frame.Controls.Add(chart, 0, 0);
        frame.Controls.Add(names, 0, 1);
        CrimsonTheme.WithSurface(frame, Surface.Card);
        return frame;
    }
}
