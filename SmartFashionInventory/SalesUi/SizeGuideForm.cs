using System.Globalization;
using System.IO;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;

namespace SmartFashionInventory.SalesUi;

internal sealed record SizeGuideSelection(int LocationId, SizeGuideProduct Product, int Quantity = 1);

internal sealed class SizeGuideForm : CrimsonForm
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly string[] Fits = ["Dar Kalıp", "Normal Kalıp", "Rahat Kalıp", "Oversize"];
    private static readonly string[] SizePreferences = ["Belirtilmedi", "XXS", "XS", "S", "M", "L", "XL", "2XL", "3XL", "4XL", "5XL"];
    private readonly ComboBoxEdit _location;
    private readonly ComboBoxEdit _category;
    private readonly ComboBoxEdit _productType;
    private readonly SpinEdit _height;
    private readonly SpinEdit _weight;
    private readonly SpinEdit _chest;
    private readonly SpinEdit _waist;
    private readonly SpinEdit _hip;
    private readonly ComboBoxEdit _size;
    private readonly ComboBoxEdit _fit;
    private readonly CheckEdit _consent = new() { Text = "Gemini’ye gönderimi onaylıyorum", AccessibleName = "Gemini gönderim onayı" };
    private readonly LabelControl _status = CrimsonTheme.Label("", muted: true);
    private readonly System.Windows.Forms.ProgressBar _progress = new()
    {
        Style = ProgressBarStyle.Marquee, TabStop = false, Visible = false, Height = 16,
        AccessibleName = "Beden rehberi yükleniyor"
    };
    private readonly SimpleButton _recommend = StaffUi.Button("Beden Önerisi Al", primary: true);
    private readonly SimpleButton _retryOptions = StaffUi.Button("Seçenekleri Yenile");
    private readonly SimpleButton _cancelRequest = StaffUi.Button("İsteği İptal Et");
    private readonly TableLayoutPanel _fields;
    private readonly TableLayoutPanel _result;
    private readonly CancellationTokenSource _lifetime = new();
    private StaffApiClient? _client;
    private WorkLocation[] _sites = [];
    private SizeGuideFilter[] _filters = [];
    private int[] _categories = [];
    private string[] _types = [];
    private CancellationTokenSource? _request;
    private int _optionsVersion;
    private bool _loadingOptions;
    private bool _closed;

    internal SizeGuideSelection? Selection { get; private set; }

    public SizeGuideForm()
    {
        Text = AssistantCapabilities.SizeGuideTitle;
        ClientSize = new Size(1060, 752);
        MinimumSize = new Size(760, 540);
        StartPosition = FormStartPosition.CenterParent;
        var outer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(CrimsonTheme.Gutter)
        };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(outer);
        var title = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, RowCount = 2 };
        title.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        title.Controls.Add(new LabelControl { Text = Text, Dock = DockStyle.Fill, Appearance = { Font = Studio.Display } }, 0, 0);
        var lead = CrimsonTheme.Label("Müşteriye, seçilen reyondaki ürünler arasından yaklaşık bir beden önerin.", muted: true);
        lead.Dock = DockStyle.Top;
        title.Controls.Add(lead, 0, 1);
        outer.Controls.Add(title, 0, 0);

        var panes = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 10, 0, 0) };
        panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47));
        panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53));
        var formPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, CrimsonTheme.Gap, 0) };
        var guidePanel = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        CrimsonTheme.WithCard(formPanel);
        CrimsonTheme.WithCard(guidePanel);
        panes.Controls.Add(formPanel, 0, 0);
        panes.Controls.Add(guidePanel, 1, 0);
        outer.Controls.Add(panes, 0, 1);
        _fields = StaffUi.Layout(formPanel, themedScroll: true);
        _fields.Padding = new Padding(14);
        _result = StaffUi.Layout(guidePanel, themedScroll: true);
        _result.Padding = new Padding(14);

        var scope = Columns(_fields);
        _location = StaffUi.Choice(scope.Left, "Satış Konumu");
        _category = StaffUi.Choice(scope.Right, "Kategori");
        _productType = StaffUi.Choice(_fields, "Ürün Türü");
        var (primary, optional) = Columns(_fields);
        _height = Measure(primary, "Boy (cm)", 230);
        _weight = Measure(primary, "Kilo (kg)", 250);
        _chest = Measure(optional, "Göğüs (cm) · isteğe bağlı", 200);
        _waist = Measure(optional, "Bel (cm) · isteğe bağlı", 200);
        _hip = Measure(optional, "Kalça (cm) · isteğe bağlı", 200);
        var (sizes, fits) = Columns(_fields);
        _size = StaffUi.Choice(sizes, "Beden Tercihi");
        StaffUi.Fill(_size, SizePreferences);
        _size.SelectedIndex = 0;
        _fit = StaffUi.Choice(fits, "Kalıp Tercihi");
        StaffUi.Fill(_fit, Fits);
        _fit.SelectedIndex = 1;
        var footer = Stack();
        outer.Controls.Add(footer, 0, 2);
        footer.Add(CrimsonTheme.Label("Mağazanın ölçü tablosu eşleşmezse yaklaşık ölçü aralıkları Google Gemini’ye gönderilir.", CrimsonTheme.Caption, muted: true));
        footer.Add(_consent);
        footer.Add(_progress);
        footer.Add(_status);
        var actions = StaffUi.Actions(footer);
        CrimsonTheme.WithButton(_recommend, primary: true, icon: "fit");
        var close = StaffUi.Button("Kapat");
        close.DialogResult = DialogResult.Cancel;
        _cancelRequest.Visible = false;
        _retryOptions.Visible = false;
        actions.Controls.AddRange([_recommend, _retryOptions, _cancelRequest, close]);
        CancelButton = close;
        AcceptButton = _recommend;
        _recommend.Enabled = false;
        RenderEmpty("Beden önerisi", "Ürün türünü ve ölçüleri girin. Öneri burada görüntülenir.");
    }

    internal SizeGuideForm(StaffApiClient client, WorkLocation[] sites, int? selected) : this()
    {
        _client = client;
        _sites = sites;
        StaffUi.Fill(_location, sites.Select(s => s.Name));
        if (sites.Length > 0) _location.SelectedIndex = Math.Max(0, Array.FindIndex(sites, x => x.Id == selected));
        Shown += async (_, _) => await LoadOptionsAsync();
        _location.SelectedIndexChanged += async (_, _) => await LoadOptionsAsync();
        _category.SelectedIndexChanged += (_, _) => FillTypes();
        foreach (var field in new BaseEdit[] { _productType, _height, _weight, _chest, _waist, _hip, _size, _fit, _consent })
            field.EditValueChanged += (_, _) =>
            {
                if (_request is null && !_loadingOptions)
                {
                    RenderEmpty("Beden önerisi", "Girdi ve tercihlerinizle yeni bir öneri alabilirsiniz.");
                    ShowStatus("", Tone.Neutral);
                }
            };
        _recommend.Click += async (_, _) => await RecommendAsync();
        _retryOptions.Click += async (_, _) => await LoadOptionsAsync();
        _cancelRequest.Click += (_, _) => _request?.Cancel();
        FormClosed += (_, _) => Stop();
    }

    private async Task LoadOptionsAsync()
    {
        if (_client is null || _closed) return;
        var version = ++_optionsVersion;
        _types = [];
        _filters = [];
        StaffUi.Fill(_category, []);
        StaffUi.Fill(_productType, []);
        RenderEmpty("Beden önerisi", "Öneri için ürün türünü ve ölçüleri seçin.");
        if (_location.SelectedIndex < 0 || _location.SelectedIndex >= _sites.Length)
        {
            ShowStatus("Beden rehberi için yetkili satış konumu bulunamadı.", Tone.Warning);
            return;
        }

        _loadingOptions = true;
        _recommend.Enabled = _retryOptions.Visible = false;
        ShowStatus("Ürün seçenekleri yükleniyor…", Tone.Info);
        try
        {
            var options = await _client.SizeGuideOptionsAsync(_sites[_location.SelectedIndex].Id, _lifetime.Token);
            if (_closed || version != _optionsVersion) return;
            _filters = options;
            var categories = options.DistinctBy(x => x.CategoryId).ToArray();
            _categories = categories.Select(x => x.CategoryId).ToArray();
            StaffUi.Fill(_category, categories.Select(x => x.Category));
            if (categories.Length > 0) _category.SelectedIndex = 0;
            ShowStatus(categories.Length == 0 ? "Bu konumda öneri için kullanılabilir ürün yok." : "", Tone.Neutral);
        }
        catch (OperationCanceledException) when (_closed) { }
        catch (Exception error)
        {
            if (!_closed && version == _optionsVersion)
            {
                ShowStatus(StaffUi.ErrorMessage(error), Tone.Danger);
                _retryOptions.Visible = true;
            }
        }
        finally
        {
            if (!_closed && version == _optionsVersion)
            {
                _loadingOptions = false;
                _recommend.Enabled = _types.Length > 0;
            }
        }
    }

    private void FillTypes()
    {
        _types = _category.SelectedIndex < 0 ? [] : _filters.Where(x => x.CategoryId == _categories[_category.SelectedIndex])
            .Select(x => x.ProductType).Distinct(StringComparer.Ordinal).ToArray();
        StaffUi.Fill(_productType, _types);
        if (_types.Length > 0) _productType.SelectedIndex = 0;
        _recommend.Enabled = !_loadingOptions && _types.Length > 0;
    }

    private async Task RecommendAsync()
    {
        if (_client is null || _request is not null || _loadingOptions || _closed ||
            _location.SelectedIndex < 0 || _category.SelectedIndex < 0 || _productType.SelectedIndex < 0) return;
        if (Read(_height) is not (>= 100 and <= 230) || Read(_weight) is not (>= 30 and <= 250))
        {
            ShowStatus("Boy için 100–230 cm, kilo için 30–250 kg girin.", Tone.Warning);
            (Read(_height) is >= 100 and <= 230 ? _weight : _height).Focus();
            return;
        }
        if (!_consent.Checked)
        {
            ShowStatus("Öneri almadan önce Gemini gönderimini onaylayın.", Tone.Warning);
            _consent.Focus();
            return;
        }
        var input = new SizeGuideRequest(_sites[_location.SelectedIndex].Id, _categories[_category.SelectedIndex],
            _types[_productType.SelectedIndex], Read(_height)!.Value, Read(_weight)!.Value, Read(_chest), Read(_waist), Read(_hip),
            _size.SelectedIndex > 0 ? _size.Text : null, (SizeGuideFit)(_fit.SelectedIndex + 1), true);

        using var request = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _request = request;
        _fields.Enabled = _consent.Enabled = _recommend.Enabled = false;
        _progress.Visible = _cancelRequest.Visible = true;
        RenderEmpty("Öneri hazırlanıyor", "Yetkili stok ve beden seçenekleri denetleniyor…");
        ShowStatus("Ölçü ve stok bilgileri denetleniyor…", Tone.Info);
        try
        {
            var result = await _client.SizeGuideAsync(input, request.Token);
            if (_closed) return;
            if (result.Recommendation is { } match)
            {
                await RenderRecommendationAsync(result, match);
                if (!_closed) ShowStatus("Stok ve fiyat doğrulandı.", Tone.Success);
            }
            else
            {
                RenderEmpty("Uygun beden bulunamadı", result.Explanation);
                ShowStatus("Ölçüleri veya ürün türünü değiştirebilirsiniz.", Tone.Info);
            }
        }
        catch (OperationCanceledException)
        {
            if (!_closed)
            {
                RenderEmpty("İstek iptal edildi", "Ölçüleri değiştirmeden yeniden deneyebilirsiniz.");
                ShowStatus("İstek iptal edildi.", Tone.Warning);
            }
        }
        catch (Exception error)
        {
            if (!_closed)
            {
                RenderEmpty("Beden önerisi alınamadı", StaffUi.ErrorMessage(error));
                ShowStatus("Ölçüler bu pencerede duruyor. Hazır olduğunuzda yeniden deneyin.", Tone.Warning);
            }
        }
        finally
        {
            _request = null;
            if (!_closed)
            {
                _fields.Enabled = _consent.Enabled = _recommend.Enabled = true;
                _progress.Visible = _cancelRequest.Visible = false;
            }
        }
    }

    private async Task RenderRecommendationAsync(SizeGuideResponse result, SizeGuideProduct primary)
    {
        ClearResult();
        StaffUi.Heading(_result, "Önerilen Beden");
        var photo = new PictureBox { Height = 78, SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "Önerilen ürün görseli" };
        photo.Visible = false;
        var card = ProductCard(result.LocationId, primary, $"Önerilen kalıp tercihi: {Fits[(int)result.Fit - 1]}", photo);
        _result.Add(card);
        _result.Add(CrimsonTheme.Label(result.Explanation));
        _result.Add(CrimsonTheme.Label(result.Evidence == "chart"
                ? "Kaynak: Mağazanın ürüne özel ölçü tablosu. Deneme önerilir."
                : "Belirsizlik yüksek: Ürüne özel ölçü tablosu kullanılmadı. Uygunluğu ürünü deneyerek kontrol edin.",
            CrimsonTheme.Caption, muted: true));
        if (result.Alternatives.Length != 0)
        {
            StaffUi.Heading(_result, "Alternatif Bedenler ve Renkler");
            foreach (var alternative in result.Alternatives)
                _result.Add(ProductCard(result.LocationId, alternative, null, null));
        }

        if (!primary.HasImage || _client is null) return;
        try
        {
            var image = await _client.GetAsync<ProductImagePayload>($"/catalog/variants/{primary.ProductId}/image?locationId={result.LocationId}");
            if (_closed || photo.IsDisposed) return;
            using var stream = new MemoryStream(image.Png);
            using var decoded = Image.FromStream(stream);
            photo.Image = new Bitmap(decoded);
            photo.Show();
        }
        catch (Exception error) when (error is StaffApiException or ArgumentException) { }
    }

    private Control ProductCard(int location, SizeGuideProduct product, string? fit, PictureBox? photo)
    {
        var card = Stack();
        card.Padding = new Padding(10, 4, 10, 4);
        CrimsonTheme.WithSurface(card, Surface.Raised);
        if (photo is not null)
        {
            card.Add(photo);
            photo.Disposed += (_, _) => photo.Image?.Dispose();
        }
        card.Add(CrimsonTheme.Label($"{product.Size}  ·  {product.Name}", CrimsonTheme.Section));
        card.Add(CrimsonTheme.Label($"SKU {product.Sku}  ·  {product.Color}  ·  {(product.PriceKurus / 100m).ToString("N2", Turkish)} ₺"));
        var stock = CrimsonTheme.Label($"Stokta {product.Available}", CrimsonTheme.Strong);
        CrimsonTheme.SetTone(stock, Tone.Success);
        card.Add(stock);
        if (fit is not null) card.Add(CrimsonTheme.Label(fit, CrimsonTheme.Caption, muted: true));
        var add = StaffUi.Button("Sepete Ekle", primary: fit is not null);
        add.AccessibleName = fit is not null ? "Sepete Ekle" : $"Sepete Ekle · {product.Sku}";
        CrimsonTheme.WithButton(add, primary: fit is not null, icon: "purchase");
        add.Click += (_, _) =>
        {
            Selection = new SizeGuideSelection(location, product);
            DialogResult = DialogResult.OK;
        };
        StaffUi.Actions(card).Controls.Add(add);
        return card;
    }

    private void RenderEmpty(string title, string detail)
    {
        ClearResult();
        _result.Add(Studio.Badge("fit","BEDEN REHBERİ"));
        StaffUi.Heading(_result, title);
        _result.Add(CrimsonTheme.Label(detail, muted: true));
    }

    private void ClearResult()
    {
        _result.SuspendLayout();
        foreach (Control old in _result.Controls.Cast<Control>().ToArray()) old.Dispose();
        _result.RowStyles.Clear();
        _result.RowCount = 0;
        _result.ResumeLayout();
    }

    private void ShowStatus(string text, Tone tone) => DesktopLayout.Status(_status, text, tone);

    private static (TableLayoutPanel Left, TableLayoutPanel Right) Columns(TableLayoutPanel parent)
    {
        var row = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, RowCount = 1 };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var left = Stack();
        var right = Stack();
        row.Controls.Add(left, 0, 0);
        row.Controls.Add(right, 1, 0);
        parent.Add(row);
        return (left, right);
    }

    private static TableLayoutPanel Stack()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return panel;
    }

    private static SpinEdit Measure(TableLayoutPanel panel, string label, int max)
    {
        var control = NewStockRequestForm.Quantity(0, max, 0);
        control.AccessibleName = label;
        control.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
        control.EditValue = null;
        panel.Add(CrimsonTheme.Label(label, CrimsonTheme.Caption));
        panel.Add(control);
        return control;
    }

    private static int? Read(SpinEdit field) => field.EditValue is null || field.Value == 0 ? null : (int)field.Value;

    private void Stop()
    {
        if (_closed) return;
        _closed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Stop();
        base.Dispose(disposing);
    }
}
