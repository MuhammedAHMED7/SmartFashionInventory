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
    private readonly StaffProfile _profile;
    private readonly TableLayoutPanel _body = Columns(100);
    private readonly LabelControl _status = CrimsonTheme.Label("", CrimsonTheme.Caption, true);
    private readonly TableLayoutPanel _metrics = Columns(100);
    private readonly Panel _chartHost = new() { Dock = DockStyle.Fill };
    private readonly ComboBoxEdit _chartOptions = new() { AccessibleName = "Gösterge grafiği", Width = 215 };
    private readonly Panel _distribution = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Panel _top = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Panel _news = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Panel _tips = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private ReportMetric[] _managerMetrics=[];
    private bool _expanded;
    private readonly SimpleButton _expand = StaffUi.Button("Tüm göstergeler");
    private ReportType[] _charts = [];
    private bool _loading, _changingOptions;
    private int _chartVersion;

    internal WorkspaceHome(StaffApiClient client, StaffProfile profile, string title, IEnumerable<(string Text, string Icon, Action Open)> actions)
    {
        _client = client;
        _profile = profile;
        AutoScroll = true;
        AccessibleName = title;
        _body.Padding = new Padding(16, 5, 16, 0);
        _body.RowCount = 5;
        _body.RowStyles.Add(new(SizeType.AutoSize));
        _body.RowStyles.Add(new(SizeType.Absolute, 88));
        _body.RowStyles.Add(new(SizeType.Percent, 51));
        _body.RowStyles.Add(new(SizeType.Percent, 49));
        _body.RowStyles.Add(new(SizeType.AutoSize));
        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty };
        var greeting = CrimsonTheme.Label(profile.Role.Code=="manager"?"Yönetim özeti":"Merhaba, " + profile.DisplayName.Split(' ')[0], Studio.Display);
        greeting.AutoSizeMode = LabelAutoSizeMode.Default;
        greeting.Margin = new Padding(6, 8, 18, 4);
        tools.Controls.Add(greeting);
        if (profile.Role.Code=="manager")
        {
            _expand.Click+=(_,_)=>{
                _expanded=!_expanded;
                _expand.Text=_expanded?"Özet görünüm":"Tüm göstergeler";
                RenderMetrics(_managerMetrics);
            };
            tools.Controls.Add(_expand);
        }
        foreach (var action in actions)
        {
            var button = StaffUi.Button(action.Text);
            CrimsonTheme.WithButton(button, action.Text=="Raporlar", action.Icon);
            button.Click += (_, _) => action.Open();
            tools.Controls.Add(button);
        }
        var reload = StaffUi.Button("Yenile");
        CrimsonTheme.WithButton(reload, icon: "refresh");
        reload.Click += async (_, _) => await LoadAsync();
        tools.Controls.Add(reload);
        _body.Controls.Add(tools, 0, 0);
        _body.Controls.Add(_metrics, 0, 1);
        var middle = Columns(59, 41);
        var ownSales = profile.Role.Code is "salesperson" or "cashier";
        var chart = Card(ownSales ? "Son 7 gün  ·  Satılan adet" : "Satış ve hareket trendi", _chartHost);
        _chartOptions.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _chartOptions.SelectedIndexChanged += async (_, _) => { if (!_changingOptions) await LoadChartAsync(); };
        if (!ownSales) chart.Controls.Add(_chartOptions, 1, 0);
        middle.Controls.Add(chart, 0, 0);
        middle.Controls.Add(Card("Reyonlara göre stok", _distribution), 1, 0);
        _body.Controls.Add(middle, 0, 2);
        var bottom = Columns(36, 34, 30);
        bottom.Controls.Add(Card(profile.Role.Code is "salesperson" or "manager" ? "Çok satanlar  ·  30 gün" : "İşlem özeti", _top), 0, 0);
        bottom.Controls.Add(Card("Son işlemler ve bildirimler", _news), 1, 0);
        var assistantCard=Card("Asistan önerileri",_tips);
        CrimsonTheme.WithSurface(assistantCard,Surface.Wine);
        var chat=actions.FirstOrDefault(a=>a.Text=="Yapay Zekâ Asistanı");
        if (chat.Open!=null)
        {
            var button=new HomeAction("Sohbet","sparkle",true) { Size=new Size(108,32) };
            button.Click+=(_,_)=>chat.Open();
            assistantCard.Controls.Add(button,1,0);
        }
        bottom.Controls.Add(assistantCard, 2, 0);
        _body.Controls.Add(bottom, 0, 3);
        _body.Controls.Add(_status, 0, 4);
        _body.Dock = DockStyle.None;
        Controls.Add(_body);
        _distribution.Resize += (_, _) => SpaceRows(_distribution, 45, 94);
        _top.Resize += (_, _) => SpaceRows(_top, 47, 106);
        _news.Resize += (_, _) => SpaceLines(_news);
        _tips.Resize += (_, _) => SpaceLines(_tips);
        Resize += (_, _) => Fit();
        Fit();
    }

    private static void SpaceRows(Panel host, int min, int max)
    {
        var height = Math.Clamp(host.ClientSize.Height / Math.Max(3, host.Controls.Count),
            CrimsonTheme.Pixels(host, min), CrimsonTheme.Pixels(host, max));
        foreach (var row in host.Controls.OfType<Panel>()) row.Height = height;
    }

    private static void SpaceLines(Panel host)
    {
        var pad = Math.Clamp((host.Height - CrimsonTheme.Pixels(host, 168)) / 14, 0, 15);
        foreach (var line in host.Controls.OfType<LabelControl>()) line.Padding = new Padding(2, 3 + pad, 4, 5 + pad);
    }

    private void Fit()
    {
        var height = Math.Max(ClientSize.Height, CrimsonTheme.Pixels(this, 580));
        _body.Size = new Size(Math.Max(ClientSize.Width, CrimsonTheme.Pixels(this, 944)), height);
    }

    private static TableLayoutPanel Columns(params float[] widths)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = widths.Length, Margin = Padding.Empty };
        foreach (var width in widths) panel.ColumnStyles.Add(new(SizeType.Percent, width));
        return panel;
    }

    private static TableLayoutPanel Card(string title, Control body)
    {
        var card = Columns(100, 0);
        card.ColumnStyles[1].SizeType = SizeType.AutoSize;
        card.RowStyles.Add(new(SizeType.AutoSize));
        card.RowStyles.Add(new(SizeType.Percent, 100));
        card.Padding = new Padding(10, 7, 10, 6);
        card.Margin = new Padding(5);
        CrimsonTheme.WithCard(card);
        var label = CrimsonTheme.Label(title, Studio.Subtitle);
        label.Margin = new Padding(3, 4, 3, 7);
        card.Controls.Add(label, 0, 0);
        card.Controls.Add(body, 0, 1);
        card.SetColumnSpan(body, 2);
        return card;
    }

    internal async Task LoadAsync()
    {
        if (_loading || IsDisposed) return;
        _loading = true;
        DesktopLayout.Status(_status, "Göstergeler yükleniyor…", Tone.Info);
        try
        {
            var data = await _client.GetAsync<OperationsDashboard>("/reports/dashboard");
            var overview = await _client.GetAsync<WorkspaceOverview>("/reports/overview");
            if (IsDisposed) return;
            var seller = _profile.Role.Code == "salesperson";
            var ownSales = seller || _profile.Role.Code == "cashier";
            var items = ownSales ? overview.Today.Concat(data.Metrics.Where(m => !seller ||
                m.Label is "Kullanılabilir Stok" or "Kritik Stok" or "Kasada Bekleyen Talepler")).ToArray() : data.Metrics;
            RenderMetrics(items);
            foreach (var panel in new[] { _distribution, _top, _news, _tips }) DisposeChildren(panel);
            if (ownSales)
                ReplaceChart(OperationsChart.Create(new("sales-daily", "Son 7 gün", false), overview.Week));
            else
            {
                var selected = _chartOptions.Text;
                _charts = _profile.Role.Code=="manager" ?
                    [new ReportType("sales-week-local","Satışlar · Son 7 gün",false),..data.Charts] : data.Charts;
                _week=overview.Week;
                _changingOptions = true;
                StaffUi.Fill(_chartOptions, _charts.Select(x => x.Label));
                _chartOptions.Visible = _charts.Length > 0;
                _chartOptions.SelectedIndex = _charts.Length == 0 ? -1 : Math.Max(0, Array.FindIndex(_charts, x => x.Label == selected));
                _changingOptions = false;
                if (_charts.Length == 0) ReplaceChart(CrimsonTheme.Label("Grafik için kayıt yok.", muted: true));
                else await LoadChartAsync();
            }
            if (IsDisposed) return;
            Distribution(overview.Categories);
            if (seller || _profile.Role.Code == "manager")
            {
                if (overview.Popular.Length == 0) Line(_top, "Son 30 günde tamamlanan satış yok.");
                foreach (var product in overview.Popular.Reverse()) Popular(product);
            }
            else foreach (var m in data.Metrics.Reverse()) Line(_top, $"{m.Label}   ·   {Value(m)}");
            SpaceRows(_top, 47, 106);
            await MessagesAsync(overview.Activity);
            if (IsDisposed) return;
            await AdviceAsync();
            if (!IsDisposed) { SpaceLines(_news); SpaceLines(_tips); }
            if (!IsDisposed) DesktopLayout.Status(_status, "Göstergeler güncel.", Tone.Success);
        }
        catch (Exception error) { if (!IsDisposed) DesktopLayout.Status(_status, StaffUi.ErrorMessage(error), Tone.Danger); }
        finally { _loading = _changingOptions = false; }
    }

    private static string Value(ReportMetric metric) => metric.Money
        ? (metric.Value / 100m).ToString("N2", Turkish) + " ₺" : metric.Value.ToString("N0", Turkish);

    private void RenderMetrics(ReportMetric[] metrics)
    {
        if (_profile.Role.Code=="manager")
        {
            _managerMetrics=metrics;
            if (!_expanded)
            {
                string[] priority=["Net Satış","Kullanılabilir Stok","Kritik Stok","Bekleyen Personel Onayları","Bekleyen Stok Talepleri"];
                metrics=metrics.OrderBy(m=>Array.IndexOf(priority,m.Label) is int i && i>=0 ? i : 9).Take(4).ToArray();
            }
        }
        _metrics.SuspendLayout();
        DisposeChildren(_metrics);
        _metrics.ColumnStyles.Clear();
        var count = Math.Clamp(metrics.Length, 1, 5);
        _metrics.ColumnCount = count;
        for (var i = 0; i < count; i++) _metrics.ColumnStyles.Add(new(SizeType.Percent, 100f / count));
        var rows = Math.Max(1, (metrics.Length + count - 1) / count);
        _body.RowStyles[1].Height = CrimsonTheme.Pixels(this, rows * (ClientSize.Height>725?100:82));
        _metrics.RowCount = rows;
        _metrics.RowStyles.Clear();
        for (var i = 0; i < rows; i++) _metrics.RowStyles.Add(new(SizeType.Percent, 100f / rows));
        for (var i = 0; i < metrics.Length; i++)
        {
            var metric = metrics[i];
            var value = Value(metric);
            var icon=metric.Money || metric.Label.Contains("Satış") ? "sale" : metric.Label.Contains("Kritik") ? "warning" : metric.Label.Contains("Bekleyen") ? "bell" : "stock";
            var card=new SummaryTile(metric.Label,value,icon);
            _metrics.Controls.Add(card, i % count, i / count);
        }
        _metrics.ResumeLayout();
        _body.MinimumSize = new Size(0, CrimsonTheme.Pixels(this, 580 + (rows - 1) * 84));
        Fit();
    }

    private void Distribution(TrendPoint[] categories)
    {
        if (categories.Length == 0) { Line(_distribution, "Bu kapsamda stok kaydı yok."); return; }
        var total = categories.Sum(c => c.Value);
        foreach (var category in categories.Reverse())
        {
            var row = Columns(65, 35);
            row.RowStyles.Add(new(SizeType.Percent, 100));
            row.RowStyles.Add(new(SizeType.Absolute, 14));
            row.Dock = DockStyle.Top;
            row.Height = CrimsonTheme.Pixels(this, 45);
            row.Resize += (_, _) => row.Padding = new Padding(0, Math.Max(0, (row.Height - 45) / 2), 0, 0);
            row.Controls.Add(CrimsonTheme.Label(category.Label), 0, 0);
            row.Controls.Add(CrimsonTheme.Label(category.Value.ToString("N0", Turkish) + " adet", CrimsonTheme.Strong), 1, 0);
            var bar = new Panel { Dock = DockStyle.Fill, Height = 8 };
            int colorIndex=Array.IndexOf(categories,category)%3;
            bar.Paint += (_, e) =>
            {
                e.Graphics.Clear(CrimsonTheme.Palette.Raised);
                using var ink = new SolidBrush(colorIndex==1?CrimsonTheme.Champagne:colorIndex==2?Color.FromArgb(62,148,129):CrimsonTheme.Crimson);
                if (total > 0) e.Graphics.FillRectangle(ink, 0, 0, (float)category.Value / total * bar.Width, bar.Height);
            };
            row.Controls.Add(bar, 0, 1);
            row.SetColumnSpan(bar, 2);
            _distribution.Controls.Add(row);
        }
        SpaceRows(_distribution, 45, 94);
    }

    private static void Line(Panel parent, string text, bool bold = false)
    {
        var label = CrimsonTheme.Label(text, bold ? CrimsonTheme.Strong : CrimsonTheme.Body);
        label.Dock = DockStyle.Top;
        label.AutoSizeMode = LabelAutoSizeMode.Vertical;
        label.Padding = new Padding(2, 3, 4, 5);
        parent.Controls.Add(label);
    }

    private void Popular(PopularItem product)
    {
        var row = new Panel { Dock = DockStyle.Top, Height = CrimsonTheme.Pixels(this, 47) };
        var picture = new PictureBox { Dock = DockStyle.Left, Width = row.Height, SizeMode = PictureBoxSizeMode.Zoom };
        picture.Disposed += (_, _) => picture.Image?.Dispose();
        var label = new Label { Text = product.Name, Dock = DockStyle.Top, Height = row.Height / 2,
            Font = CrimsonTheme.Strong, AutoEllipsis = true, AccessibleDescription = product.Sku };
        var detail = CrimsonTheme.Label($"{product.Units:N0} adet   ·   {(product.PriceKurus / 100m).ToString("N2", Turkish)} ₺");
        detail.Dock = DockStyle.Top;
        row.Controls.AddRange([detail, label, picture]);
        row.Resize += (_, _) =>
        {
            picture.Width = row.Height;
            label.Height = row.Height / 2;
            label.TextAlign = ContentAlignment.BottomLeft;
            label.Font = row.Height >= CrimsonTheme.Pixels(row, 84) ? CrimsonTheme.Section : CrimsonTheme.Strong;
        };
        _top.Controls.Add(row);
        if (product.HasImage) _ = PhotoAsync();

        async Task PhotoAsync()
        {
            try
            {
                var data = await _client.GetAsync<ProductImagePayload>($"/catalog/variants/{product.Id}/image");
                if (!picture.IsDisposed) picture.Image = DesktopAppearance.OpenRemoteLogo(data.Png);
            }
            catch (Exception) { /* The product name and price remain available offline. */ }
        }
    }

    private async Task MessagesAsync(string[] activity)
    {
        try
        {
            var page = await _client.GetAsync<PageResult<NoticeRow>>("/notifications?page=1");
            if (IsDisposed) return;
            if (page.Items.Length == 0 && activity.Length == 0) Line(_news, "Henüz bir işlem veya bildirim yok.");
            foreach (var n in page.Items.DistinctBy(n => n.Title).Take(3).Reverse())
                Line(_news, $"{n.CreatedAt.ToLocalTime():dd.MM}  ·  {n.Title}", n.ReadAt == null);
        }
        catch (Exception) { if (!IsDisposed) Line(_news, "Bildirimlere ulaşılamadı."); }
        if (!IsDisposed) foreach (var entry in activity.Reverse()) Line(_news, entry);
    }

    private async Task AdviceAsync()
    {
        try
        {
            var options = await _client.RetailOptionsAsync(default);
            var topic = options.Topics.OrderByDescending(x => x.Code == "shortage").FirstOrDefault(x => x.Code is "products" or "shortage" or "receipts" or "purchases");
            if (IsDisposed) return;
            if (topic == null) { Line(_tips, "Bu görev için uygun öneri yok."); return; }
            var result = await _client.RetailReportAsync(new(topic.Question, topic.Code, null, null, null, false), false, default);
            if (IsDisposed) return;
            var candidate = result.Table?.Rows.OrderBy(x => x.Available).FirstOrDefault();
            if (candidate is { Available: long amount } && topic.Code is "products" or "shortage")
            {
                Line(_tips, topic.Code == "shortage" ? "Tedarik ihtiyacını kontrol edin." :
                    "Satıştan önce bu bedenin stok durumunu kontrol edin.");
                Line(_tips, $"{candidate.Name} · {candidate.Location} · {amount:N0} adet", true);
            }
            else Line(_tips, result.Advice.FirstOrDefault()?.Text ?? result.Summary);
            if (candidate?.Available == null && result.Metrics.FirstOrDefault() is { } m) Line(_tips, $"{m.Label}   ·   {Value(m)}", true);
            Line(_tips, result.Title + "  ·  Yerel analiz");
        }
        catch (Exception) { if (!IsDisposed) Line(_tips, "Öneriler şu anda alınamıyor."); }
    }

    private TrendPoint[] _week=[];
    private async Task LoadChartAsync()
    {
        var index = _chartOptions.SelectedIndex;
        var version = ++_chartVersion;
        if (index < 0 || index >= _charts.Length || IsDisposed) return;
        var kind = _charts[index];
        if(kind.Code=="sales-week-local")
        {
            ReplaceChart(OperationsChart.Create(new("sales-daily","Son 7 gün · Adet",false),_week,area:true));
            return;
        }
        ReplaceChart(CrimsonTheme.Label("Grafik yükleniyor…", muted: true));
        try
        {
            var values = await _client.GetAsync<TrendPoint[]>("/reports/" + kind.Code + "/trend");
            if (!IsDisposed && version == _chartVersion) ReplaceChart(values.Length == 1
                ? CrimsonTheme.Label($"{values[0].Label}  ·  {Value(new("", values[0].Value, kind.Financial))}", CrimsonTheme.Section)
                : OperationsChart.Create(kind, values));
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

}

internal static class OperationsChart
{
    internal static Control Create(ReportType kind, TrendPoint[] values, bool area = false)
    {
        if (values.Length == 0) return CrimsonTheme.Label("Grafik için veri bulunamadı.", muted: true);
        var timeSeries = kind.Code is "net-sales" or "sales-daily" or "sales-weekly" or "sales-monthly" or "purchase-trend" or "return-trend";
        var chart = new ChartControl { Dock = DockStyle.Fill, AccessibleName = kind.Label, CrosshairEnabled = DevExpress.Utils.DefaultBoolean.True };
        var series = new Series(kind.Financial ? "TRY" : "Adet", area ? ViewType.Area : timeSeries && values.Length >= 4 ? ViewType.Line : ViewType.Bar)
        {
            CrosshairLabelPattern = kind.Financial ? "{A}: {V:N2} ₺" : "{A}: {V:N0} adet"
        };
        if (area && series.View is AreaSeriesView fill)
        {
            series.ArgumentScaleType = ScaleType.Qualitative;
            fill.Transparency = 185;
            fill.MarkerVisibility = DevExpress.Utils.DefaultBoolean.True;
            if (fill.LineMarkerOptions is { } marker) marker.Size = 8;
            fill.Border.Thickness = 3;
            fill.Border.Visibility = DevExpress.Utils.DefaultBoolean.True;
            chart.BorderOptions.Visibility = DevExpress.Utils.DefaultBoolean.False;
            chart.Padding.All = 3;
            chart.AutoLayout = false;
        }
        if (kind.Code == "sales-daily" && !kind.Financial && series.View is LineSeriesView line)
        {
            series.ArgumentScaleType = ScaleType.Qualitative;
            line.MarkerVisibility = DevExpress.Utils.DefaultBoolean.True;
            line.LineMarkerOptions.Size = 7;
            line.LineStyle.Thickness = 3;
        }
        var sorted = timeSeries ? values.Reverse() : values.AsEnumerable();
        foreach (var value in sorted)
            series.Points.Add(new SeriesPoint(value.Label, kind.Financial ? (double)(value.Value / 100m) : value.Value));
        chart.Series.Add(series);
        if (area)
        {
            // A separate stroke keeps the line opaque when the area fill is translucent.
            var stroke = new Series("Adet", ViewType.Line) { ArgumentScaleType = ScaleType.Qualitative };
            foreach (var point in values.Reverse()) stroke.Points.Add(new SeriesPoint(point.Label, (double)point.Value));
            var lineView = (LineSeriesView)stroke.View;
            lineView.LineStyle.Thickness = 3;
            lineView.MarkerVisibility = DevExpress.Utils.DefaultBoolean.True;
            lineView.LineMarkerOptions.Size = 7;
            series.CrosshairEnabled = DevExpress.Utils.DefaultBoolean.False;
            chart.Series.Add(stroke);
        }
        chart.Legend.Visibility = DevExpress.Utils.DefaultBoolean.False;
        if (chart.Diagram is XYDiagram diagram)
        {
            if (area)
            {
                diagram.AxisX.WholeRange.SideMarginsValue = 0.2;
                diagram.AxisX.Label.Visible = true;
            }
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
