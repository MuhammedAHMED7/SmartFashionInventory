using DevExpress.XtraEditors;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

public sealed class GuideForm : XtraForm
{
    private readonly IGeminiGuideService _guideService;
    private readonly SpinEdit _boyEdit = CreateDecimalSpinEdit(50, 250, 170);
    private readonly SpinEdit _kiloEdit = CreateDecimalSpinEdit(2, 300, 65);
    private readonly ComboBoxEdit _categoryCombo = new();
    private readonly MemoEdit _preferenceMemo = new();
    private readonly SimpleButton _suggestButton = new();
    private readonly MemoEdit _resultMemo = new();
    private readonly LabelControl _statusLabel = new();

    public GuideForm(IGeminiGuideService guideService)
    {
        _guideService = guideService;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Gemini Yapay Zeka Rehberi";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(760, 650);
        ClientSize = new Size(860, 700);

        var inputPanel = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 205,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };

        var title = new LabelControl
        {
            Text = "Boy ve kilo bilgilerine göre stoktaki ürünlerden yaklaşık beden önerisi alın",
            Location = new Point(24, 18),
            AutoSizeMode = LabelAutoSizeMode.None,
            Width = 780,
            Height = 24,
            Appearance = { Font = new Font("Segoe UI", 11, FontStyle.Bold) }
        };
        inputPanel.Controls.Add(title);

        AddInputRow(inputPanel, "Boy (cm)", _boyEdit, 54);
        AddInputRow(inputPanel, "Kilo (kg)", _kiloEdit, 92);
        AddInputRow(inputPanel, "Hedef kategori", _categoryCombo, 130);
        AddInputRow(inputPanel, "Kalıp / tercih notu", _preferenceMemo, 168);

        _categoryCombo.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _categoryCombo.Properties.Items.AddRange(["Tümü", "Erkek", "Bayan", "Çocuk"]);
        _categoryCombo.SelectedIndex = 0;
        _preferenceMemo.Properties.NullValuePrompt = "Rahat kalıp, günlük, kışlık...";
        _preferenceMemo.Properties.MaxLength = 300;
        _preferenceMemo.Height = 30;

        _suggestButton.Text = "Öneri Al";
        _suggestButton.Location = new Point(665, 128);
        _suggestButton.Size = new Size(145, 34);
        _suggestButton.Appearance.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _suggestButton.Click += async (_, _) => await GetSuggestionAsync();
        inputPanel.Controls.Add(_suggestButton);

        _statusLabel.Text = "Hazır";
        _statusLabel.Location = new Point(24, 181);
        _statusLabel.Appearance.ForeColor = Color.DimGray;
        inputPanel.Controls.Add(_statusLabel);

        var resultLabel = new LabelControl
        {
            Text = "Gemini önerisi",
            Dock = DockStyle.Top,
            Height = 32,
            Padding = new Padding(24, 8, 0, 0),
            Appearance = { Font = new Font("Segoe UI", 10, FontStyle.Bold) }
        };

        _resultMemo.Dock = DockStyle.Fill;
        _resultMemo.Properties.ReadOnly = true;
        _resultMemo.Properties.ScrollBars = ScrollBars.Vertical;
        _resultMemo.Properties.NullValuePrompt = "Öneri burada görüntülenecek...";
        _resultMemo.Padding = new Padding(18);

        Controls.Add(_resultMemo);
        Controls.Add(resultLabel);
        Controls.Add(inputPanel);
    }

    private async Task GetSuggestionAsync()
    {
        try
        {
            SetBusy(true);
            _resultMemo.Text = string.Empty;
            _statusLabel.Text = "Gemini yanıtı bekleniyor...";

            var request = new GeminiGuideRequest(
                _boyEdit.Value,
                _kiloEdit.Value,
                _categoryCombo.EditValue?.ToString() ?? "Tümü",
                _preferenceMemo.Text);
            var result = await _guideService.GetGuideAsync(request);
            _resultMemo.Text = result.Message;
            _statusLabel.Text = result.Success ? "Öneri hazır" : "Öneri alınamadı";

            if (!result.Success)
            {
                XtraMessageBox.Show(this, result.Message, "Yapay Zeka Rehberi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Hata oluştu";
            _resultMemo.Text = $"Rehber çalıştırılamadı:\n{ex.Message}";
            XtraMessageBox.Show(this, _resultMemo.Text, "Yapay Zeka Rehberi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _boyEdit.Enabled = !busy;
        _kiloEdit.Enabled = !busy;
        _categoryCombo.Enabled = !busy;
        _preferenceMemo.Enabled = !busy;
        _suggestButton.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private static void AddInputRow(Control parent, string labelText, Control editor, int top)
    {
        var label = new LabelControl { Text = labelText, Location = new Point(24, top + 6), Width = 150 };
        editor.Location = new Point(180, top);
        editor.Size = new Size(455, 28);
        parent.Controls.Add(label);
        parent.Controls.Add(editor);
    }

    private static SpinEdit CreateDecimalSpinEdit(decimal minValue, decimal maxValue, decimal value)
    {
        var edit = new SpinEdit
        {
            Value = value
        };
        edit.Properties.IsFloatValue = true;
        edit.Properties.MinValue = minValue;
        edit.Properties.MaxValue = maxValue;
        edit.Properties.Increment = 0.5m;
        edit.Properties.Mask.EditMask = "n1";
        return edit;
    }
}
