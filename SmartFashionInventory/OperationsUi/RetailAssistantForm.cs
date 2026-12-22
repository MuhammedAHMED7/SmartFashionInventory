using System.Globalization;
using System.IO;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.OperationsUi;

internal sealed class RetailAssistantForm : CrimsonForm
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private readonly StaffApiClient? _client;
    private readonly Func<Task>? _openSizeGuide;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Queue<(string Speaker, string Text)> _conversation = new();
    private readonly ComboBoxEdit _topics = StaffUi.ChoiceEditor("Önerilen Sorular");
    private readonly ComboBoxEdit _sites = StaffUi.ChoiceEditor("Rapor Konumu");
    private readonly MemoEdit _question = new() { AccessibleName = "Asistan Sorusu" };
    private readonly RichTextBox _dialog = new() { Dock = DockStyle.Fill, ReadOnly = true, AccessibleName = "Asistan Konuşması",
        BorderStyle = BorderStyle.None, DetectUrls = false, ScrollBars = RichTextBoxScrollBars.Vertical, Margin = new Padding(8) };
    private readonly LabelControl _status = CrimsonTheme.Label("", muted: true);
    private readonly LabelControl _source = CrimsonTheme.Label("Rapor kaynağı ve kapsamı burada gösterilir.", muted: true);
    private readonly LabelControl _metrics = CrimsonTheme.Label("");
    private readonly CheckEdit _dates = new() { Text = "Tarih aralığı seç", AccessibleName = "Tarih aralığı seç", Enabled = false };
    private readonly DateEdit _from = DesktopLayout.DateInput("Rapor başlangıç tarihi");
    private readonly DateEdit _to = DesktopLayout.DateInput("Rapor bitiş tarihi");
    private readonly CheckEdit _provider = new() { Text = "Gemini kullan", Enabled = false, AccessibleName = "Gemini ile önerileri sırala" };
    private readonly GridControl _table = new() { Dock = DockStyle.Fill, AccessibleName = "Asistan Rapor Tablosu" };
    private readonly GridView _rows = new();
    private readonly SimpleButton _ask = StaffUi.Button("Gönder", primary: true);
    private readonly SimpleButton _suggest = StaffUi.Button("Soruyu Ekle");
    private readonly SimpleButton _new = StaffUi.Button("Yeni Sohbet");
    private readonly SimpleButton _copy = StaffUi.Button("Yanıtı Kopyala");
    private string? _answer;
    private readonly SimpleButton _retryOptions = StaffUi.Button("Tekrar Dene");
    private readonly SimpleButton _cancel = StaffUi.Button("İptal Et");
    private readonly SimpleButton _export = StaffUi.Button("PDF Olarak Kaydet");
    private readonly SimpleButton _guide = StaffUi.Button("Beden Rehberi");
    private RetailTopic[] _available = [];
    private WorkLocation[] _locations = [];
    private FitContext? _fit;
    private string? _previousQuestion, _previousTopic;
    private readonly FlowLayoutPanel _ideas=new() {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
    private Action<bool> _preview = _ => { };
    private RetailQuestion? _last;
    private CancellationTokenSource? _operation;
    private bool _closed;
    private bool _loadingOptions;

    public RetailAssistantForm()
    {
        Text = "Yapay Zekâ Asistanı";
        ClientSize = new Size(1160, 690);
        MinimumSize = new Size(710, 485);
        StartPosition = FormStartPosition.CenterParent;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(CrimsonTheme.SectionGap) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(root);

        var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        DesktopLayout.StyleToolbar(filters);
        _topics.Width = 225;
        _sites.Width = 175;
        StyleCheck(_dates);
        StyleCheck(_provider);
        _dialog.Font = CrimsonTheme.Body;
        _question.Properties.Appearance.Font = CrimsonTheme.Body;
        _question.Properties.Appearance.Options.UseFont = true;
        var day = DateTime.Today;
        _from.DateTime = new DateTime(day.Year, day.Month, 1);
        _to.DateTime = day;
        _from.Enabled = _to.Enabled = false;
        filters.Controls.AddRange([_topics, _suggest, _sites, _dates, _from, _to]);
        _topics.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _question.Properties.AcceptsReturn = true;
        _question.TabIndex = 0;
        filters.TabIndex = 1;
        _copy.Enabled = false;
        root.Controls.Add(filters, 0, 0);
        _question.Properties.NullValuePrompt = "Sorunuzu yazın…    Enter ile gönderin, Shift + Enter ile yeni satıra geçin.";
        _question.Properties.MaxLength = 400;
        _question.Dock = DockStyle.Fill;
        _question.Margin = new Padding(0, 0, 0, CrimsonTheme.Gap);
        var compose = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 8, 0, 0) };
        compose.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        compose.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        compose.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        compose.Controls.Add(_question, 0, 0);
        compose.Controls.Add(_ask, 1, 0);
        _ask.Anchor = AnchorStyles.Right;
        root.Controls.Add(compose, 0, 2);

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, TabIndex = 2 };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var chat = Card("Mağaza sohbeti", _dialog);
        var report = Card("Rapor önizlemesi", _table);
        report.RowCount = 4;
        report.RowStyles.Insert(1, new RowStyle(SizeType.AutoSize));
        report.RowStyles.Insert(2, new RowStyle(SizeType.AutoSize));
        report.SetRow(_table, 3);
        report.Controls.Add(_source, 0, 1);
        report.Controls.Add(_metrics, 0, 2);
        _source.Dock = _metrics.Dock = DockStyle.Fill;
        _source.Appearance.TextOptions.WordWrap = _metrics.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _metrics.Appearance.Font = CrimsonTheme.Strong;
        chat.Margin = new Padding(0, 0, CrimsonTheme.Gap, 0);
        content.Controls.Add(chat, 0, 0);
        var side=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
        var ideas=Card("Soru önerileri",_ideas);
        side.Controls.Add(report);
        side.Controls.Add(ideas);
        content.Controls.Add(side,1,0);
        bool showing=false;
        _preview = show =>
        {
            showing=show;
            report.Visible=show;
            ideas.Visible=!show;
            bool showIdeas=!show && _available.Length>0 && content.Width>CrimsonTheme.Pixels(this,790);
            var width=show?52:showIdeas?33:0;
            if(content.ColumnStyles[1].Width!=width)
            {
                content.ColumnStyles[0].Width=100-width;
                content.ColumnStyles[1].Width=width;
            }
        };
        content.Resize+=(_,_)=>_preview(showing);
        _preview(false);
        root.Controls.Add(content, 0, 1);
        _table.MainView = _rows;
        _table.ViewCollection.Add(_rows);
        _rows.OptionsBehavior.Editable = false;
        _rows.OptionsView.ShowGroupPanel = false;
        _rows.OptionsView.ColumnAutoWidth = false;

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, RowCount = 2 };
        footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _status.Dock = DockStyle.Top;
        footer.Controls.Add(_status, 0, 0);
        var commands = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        CrimsonTheme.WithButton(_ask, true, "send");
        CrimsonTheme.WithButton(_export, icon: "reports");
        CrimsonTheme.WithButton(_guide, icon: "fit");
        CrimsonTheme.WithButton(_retryOptions, icon: "refresh");
        _retryOptions.Visible = false;
        commands.Controls.AddRange([_new, _copy, _export, _guide, _provider, _cancel, _retryOptions]);
        _new.Click += (_, _) =>
        {
            _fit = null;
            _previousQuestion = _previousTopic = null;
            _conversation.Clear();
            _dialog.Text = _question.Text = "";
            _topics.SelectedIndex = -1;
            _sites.SelectedIndex = 0;
            _dates.Checked = false;
            ResetReport();
            Append("Asistan","Sorunuzu yazın. Gemini açıkken serbest sorular Google'a gönderilebilir. Kişisel veya gizli bilgi yazmayın.");
            DesktopLayout.Status(_status, "");
            _question.Focus();
        };
        _copy.Click += (_, _) =>
        {
            if (_answer is null) return;
            try { Clipboard.SetText(_answer); DesktopLayout.Status(_status, "Yanıt kopyalandı.", Tone.Success); }
            catch (System.Runtime.InteropServices.ExternalException) { DesktopLayout.Status(_status, "Panoya erişilemedi. Yeniden deneyin.", Tone.Warning); }
        };
        footer.Controls.Add(commands, 0, 1);
        root.Controls.Add(footer, 0, 3);

        _ask.Enabled = _cancel.Enabled = _export.Enabled = _guide.Enabled = false;
        _dates.CheckedChanged += (_, _) => _from.Enabled = _to.Enabled = _dates.Checked;
        _suggest.Enabled = false;
        _topics.SelectedIndexChanged += (_, _) => _suggest.Enabled = SelectedTopic is not null;
        _suggest.Click += (_, _) =>
        {
            if (SelectedTopic is not { } selected) return;
            _question.Text = selected.Question;
            _question.SelectionStart = _question.Text.Length;
            _question.Focus();
        };
        _ask.Click += async (_, _) => await AskAsync();
        _retryOptions.Click += async (_, _) => await LoadOptionsAsync();
        _cancel.Click += (_, _) => _operation?.Cancel();
        VisibleChanged += (_, _) => { if (!Visible) _operation?.Cancel(); };
        _export.Click += async (_, _) => await ExportAsync();
        _guide.Click += async (_, _) =>
        {
            if (_openSizeGuide is not null) await _openSizeGuide();
        };
        _question.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || e.Shift) return;
            e.SuppressKeyPress = true;
            await AskAsync();
        };
    }

    internal RetailAssistantForm(StaffApiClient client, StaffProfile profile, Func<Task>? openSizeGuide) : this()
    {
        _client = client;
        _openSizeGuide = openSizeGuide;
        Append("Asistan", "Merhaba! Sorunuzu doğrudan yazın. Satış, stok, beden veya günlük işleriniz hakkında konuşabiliriz.\n" +
            "Gemini açıkken serbest sorunuz ve önceki sorunuz Google'a gönderilebilir. Kişisel veya gizli bilgi yazmayın.");
        _provider.ToolTip="Serbest sohbet için Gemini kullanılır. Kapatırsanız yerel raporlar ve beden tahmini kullanılabilir.";
        _sites.SelectedIndexChanged += (_,_) => { _previousQuestion = _previousTopic = null; _fit = null; };
        _provider.CheckedChanged += (_,_) => _previousQuestion = _previousTopic = null;
        Shown += async (_, _) => { _question.Focus(); await LoadOptionsAsync(); };
    }

    private static void StyleCheck(CheckEdit control)
    {
        control.Properties.Appearance.Font = CrimsonTheme.Body;
        control.Properties.Appearance.Options.UseFont = true;
        control.Width = TextRenderer.MeasureText(control.Text, CrimsonTheme.Body).Width + CrimsonTheme.IconSize + 2 * CrimsonTheme.Gap;
        control.MinimumSize = new Size(0, CrimsonTheme.RowHeight);
    }

    private static TableLayoutPanel Card(string title, Control content)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Padding = new Padding(CrimsonTheme.Gap), Margin = Padding.Empty };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        CrimsonTheme.WithCard(panel);
        panel.Controls.Add(DesktopLayout.Section(title), 0, 0);
        panel.Controls.Add(content, 0, 1);
        return panel;
    }

    private async Task LoadOptionsAsync()
    {
        if (_client is null || _closed || _loadingOptions) return;
        _loadingOptions = true;
        _retryOptions.Visible = false;
        _ask.Enabled = false;
        DesktopLayout.Status(_status, "Sorular yükleniyor…", Tone.Info);
        try
        {
            var options = await _client.RetailOptionsAsync(_lifetime.Token);
            if (_closed) return;
            _available = options.Topics;
            foreach(Control old in _ideas.Controls.Cast<Control>().ToArray())old.Dispose();
            foreach(var topic in _available)
            {
                var idea=StaffUi.Button(topic.Title);
                CrimsonTheme.WithButton(idea,icon:"sparkle");
                idea.MinimumSize=new Size(CrimsonTheme.Pixels(this,194),CrimsonTheme.Pixels(this,43));
                idea.Click+=(_,_)=>{
                    _topics.SelectedIndex=Array.IndexOf(_available,topic);
                    _suggest.PerformClick();
                };
                _ideas.Controls.Add(idea);
            }
            _preview(false);
            StaffUi.Fill(_topics, _available.Select(t => t.Title));
            _topics.Properties.NullValuePrompt = "Önerilen sorulardan seçin";
            _guide.Enabled = _openSizeGuide is not null && options.SizeGuideLocations.Length > 0;
            _provider.Enabled = options.GeminiEnabled;
            _topics.SelectedIndex = -1;
            _locations = _available.SelectMany(x => x.Locations).DistinctBy(x => x.Id).ToArray();
            StaffUi.Fill(_sites, new[] { "Yetkili tüm konumlar" }.Concat(_locations.Select(x => x.Name)));
            _sites.SelectedIndex = 0;
            _provider.Checked = options.GeminiEnabled;
            _dates.Enabled = true;
            _guide.Visible = _guide.Enabled;
            if (Visible) _question.Focus();
            _ask.Enabled = true;
            DesktopLayout.Status(_status, "");
        }
        catch (OperationCanceledException) when (_closed) { }
        catch (Exception error) when (!_closed)
        {
            DesktopLayout.Status(_status, StaffUi.ErrorMessage(error), Tone.Warning);
            _retryOptions.Visible = true;
        }
        finally { _loadingOptions = false; }
    }

    private void ResetReport()
    {
        _preview(false);
        _last = null;
        _answer = null;
        _export.Enabled = _copy.Enabled = false;
        _table.DataSource = null;
        _rows.Columns.Clear();
        _source.Text = "Rapor oluşturmak için bir soru gönderin.";
        _metrics.Text = "";
    }

    private RetailTopic? SelectedTopic => _topics.SelectedIndex >= 0 ? _available[_topics.SelectedIndex] : null;

    private async Task AskAsync()
    {
        var text = _question.Text.Trim();
        if (_client is null || _closed || !_ask.Enabled || text.Length == 0) return;
        var matchedTopic = SelectedTopic is { } topic && text == topic.Question ? topic.Code : null;
        var input = new RetailQuestion(text, matchedTopic, _sites.SelectedIndex > 0 ? _locations[_sites.SelectedIndex - 1].Id : null,
            _dates.Checked ? DateOnly.FromDateTime(_from.DateTime) : null, _dates.Checked ? DateOnly.FromDateTime(_to.DateTime) : null,
            _provider.Enabled && _provider.Checked, _fit, true, _previousQuestion, _previousTopic);
        await RunAsync(async stop =>
        {
            ResetReport();
            Append("Siz", text);
            var result = await _client.RetailReportAsync(input, export: false, stop);
            if (_closed) return;
            stop.ThrowIfCancellationRequested();
            if (_question.Text.Trim() == text) _question.Text = "";
            if (result.Topic != "unknown") _fit = result.Fit;
            _previousQuestion = result.Topic=="guide" ? null : text;
            _previousTopic = result.Topic;
            _preview(result.Table != null);
            var period = RangeText(result);
            _source.Text = $"{result.Title} · {result.Scope}\n{period}\n{result.Source.Replace("PostgreSQL · ", "")}";
            _metrics.Text = string.Join("   ·   ", result.Metrics.Select(m => m.Label + " " +
                (m.Money ? (m.Value / 100m).ToString("N2", Turkish) + " ₺" : m.Value.ToString("N0", Turkish))));
            if (result.Table is { } table)
            {
                ReportForm.FillGrid(_table, _rows, table, compact: true);
                _rows.OptionsView.ColumnAutoWidth = _rows.Columns.Count <= 4;
                _last = input with { Topic = result.Topic, From = result.From, To = result.To };
            }
            var advice = string.Join(Environment.NewLine, result.Advice.Select(a => "• " + a.Text + (a.Evidence is null ? "" : $" [{a.Evidence}]")));
            var highlights = result.Topic is "best" or "mix" or "slow" or "replenish" or "shortage" or "products" &&
                result.Table is { Rows.Length: > 0 } data ? string.Join(Environment.NewLine, data.Rows.Take(3).Select(r =>
                    $"{r.Name} ({r.Sku}) · {(r.Available is long stock ? $"{r.Location} · {stock} adet · {r.Status}" : $"{r.Quantity} adet")}")) +
                    Environment.NewLine + Environment.NewLine : "";
            _answer = highlights + result.Summary + (result.Metrics.Length == 0 ? "" : Environment.NewLine + _metrics.Text) +
                (advice.Length == 0 ? "" : Environment.NewLine + advice);
            var source = result.Mode switch
            {
                "gemini" => "Gemini AI",
                "cached" => "PostgreSQL yerel raporu · Önceki öneri",
                "offline" when result.Table != null || result.Metrics.Length > 0 => "Gemini bağlantısı kullanılamıyor · PostgreSQL yerel raporu",
                "offline" => "Gemini bağlantısı kullanılamıyor · Yerel değerlendirme",
                _ when result.Table != null || result.Metrics.Length > 0 => "PostgreSQL yerel raporu",
                _ => "Yerel değerlendirme"
            };
            Append("Asistan", _answer + "\n" + (result.Notice ?? source));
            _copy.Enabled = true;
            DesktopLayout.Status(_status, result.Notice ?? source, result.Mode == "offline" || result.Notice != null ? Tone.Warning : Tone.Success);
        });
    }

    private async Task ExportAsync()
    {
        if (_client is null || _last is not { } input || _operation is not null) return;
        using var save = new SaveFileDialog { FileName = "magaza-raporu.pdf", Filter = "PDF|*.pdf" };
        if (save.ShowDialog(DialogOwner) != DialogResult.OK) return;
        await RunAsync(async stop =>
        {
            var result = await _client.RetailReportAsync(input with { UseGemini = false }, export: true, stop);
            if (_closed || result.Table is null) return;
            using var output = File.Create(save.FileName);
            ReportForm.ExportPdf(result.Table, $"{result.Title} · {result.Scope}\n{RangeText(result)} · {result.Source}", output);
            DesktopLayout.Status(_status, "PDF kaydedildi.", Tone.Success);
        });
    }

    private async Task RunAsync(Func<CancellationToken, Task> operation)
    {
        if (_closed || _operation is not null) return;
        using var request = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _operation = request;
        _new.Enabled = _ask.Enabled = _export.Enabled = false;
        _cancel.Enabled = true;
        DesktopLayout.Status(_status, "Yetkili kayıtlar inceleniyor…", Tone.Info);
        try { await operation(request.Token); }
        catch (OperationCanceledException)
        {
            if (!_closed) DesktopLayout.Status(_status, "İstek iptal edildi.", Tone.Warning);
        }
        catch (Exception error)
        {
            if (!_closed) DesktopLayout.Status(_status, StaffUi.ErrorMessage(error), Tone.Warning);
        }
        finally
        {
            _operation = null;
            if (!_closed)
            {
                _new.Enabled = _ask.Enabled = true;
                if (Visible) _question.Focus();
                _cancel.Enabled = false;
                _export.Enabled = _last is not null;
            }
        }
    }

    private static string RangeText(RetailAnswer result) => result.From is { } from && result.To is { } to
        ? $"{from:dd.MM.yyyy} – {to:dd.MM.yyyy}" : $"Güncel · {result.AsOf.ToLocalTime():dd.MM.yyyy HH:mm}";

    private void Append(string speaker, string text)
    {
        if (_conversation.Count == 80) _conversation.Dequeue();
        _conversation.Enqueue((speaker, text));
        RenderMessages();
    }

    protected override void RefreshAppearance()
    {
        base.RefreshAppearance();
        RenderMessages();
    }

    private void RenderMessages()
    {
        var palette = CrimsonTheme.Palette;
        _dialog.BackColor = palette.Card;
        _dialog.Clear();
        foreach (var (speaker, message) in _conversation)
        {
            _dialog.Select(_dialog.TextLength, 0);
            bool reply = speaker == "Asistan";
            int pad = CrimsonTheme.Pixels(this,12);
            _dialog.SelectionAlignment = reply ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            _dialog.SelectionIndent = reply ? pad : pad*3;
            _dialog.SelectionRightIndent = reply ? pad*3 : pad;
            _dialog.SelectionBackColor = palette.Card;
            _dialog.SelectionFont = CrimsonTheme.Strong;
            _dialog.SelectionColor = speaker == "Asistan" ? palette.Focus : palette.InfoInk;
            _dialog.AppendText(speaker + "\n");
            _dialog.SelectionFont = CrimsonTheme.Body;
            _dialog.SelectionColor = palette.Text;
            _dialog.SelectionBackColor = reply ? palette.Raised : palette.Selected;
            _dialog.AppendText(message);
            _dialog.SelectionBackColor = palette.Card;
            _dialog.AppendText("\n\n");
        }
        _dialog.SelectionStart = _dialog.TextLength;
        _dialog.ScrollToCaret();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_closed)
        {
            _closed = true;
            _lifetime.Cancel();
            _lifetime.Dispose();
        }
        base.Dispose(disposing);
    }
}
