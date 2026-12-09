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
        MinimumSize = new Size(400, 560);
        ClientSize = new Size(860, 700);
        AutoScaleMode = AutoScaleMode.Font;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            ColumnCount = 1,
            RowCount = 4,
            AutoScroll = true
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var title = new LabelControl
        {
            Text = "Boy ve kilo bilgilerine göre stoktaki ürünlerden yaklaşık beden önerisi alın",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 38,
            Appearance = { Font = new Font("Segoe UI", 11, FontStyle.Bold) }
        };

        var inputs = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 4
        };
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < inputs.RowCount; row++)
        {
            inputs.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        _boyEdit.Dock = DockStyle.Fill;
        _kiloEdit.Dock = DockStyle.Fill;
        _categoryCombo.Dock = DockStyle.Fill;
        _categoryCombo.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _categoryCombo.Properties.Items.AddRange(["Tümü", "Erkek", "Bayan", "Çocuk"]);
        _categoryCombo.SelectedIndex = 0;
        _preferenceMemo.Dock = DockStyle.Fill;
        _preferenceMemo.Height = 52;
        _preferenceMemo.Properties.NullValuePrompt = "Rahat kalıp, günlük, kışlık...";
        _preferenceMemo.Properties.MaxLength = 300;

        AddInputRow(inputs, 0, "Boy (cm)", _boyEdit);
        AddInputRow(inputs, 1, "Kilo (kg)", _kiloEdit);
        AddInputRow(inputs, 2, "Hedef kategori", _categoryCombo);
        AddInputRow(inputs, 3, "Kalıp / tercih notu", _preferenceMemo);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(150, 12, 0, 12)
        };
        _suggestButton.Text = "Öneri Al";
        _suggestButton.Width = 130;
        _suggestButton.Height = 34;
        _suggestButton.Appearance.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _suggestButton.Click += async (_, _) => await GetSuggestionAsync();
        _statusLabel.Text = "Hazır";
        _statusLabel.AutoSizeMode = LabelAutoSizeMode.None;
        _statusLabel.Width = 300;
        _statusLabel.Height = 34;
        _statusLabel.Appearance.ForeColor = Color.DimGray;
        _statusLabel.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        actions.Controls.Add(_suggestButton);
        actions.Controls.Add(_statusLabel);

        var resultLabel = new LabelControl
        {
            Text = "Gemini önerisi",
            Dock = DockStyle.Fill,
            Height = 30,
            Appearance = { Font = new Font("Segoe UI", 10, FontStyle.Bold) }
        };
        _resultMemo.Dock = DockStyle.Fill;
        _resultMemo.Properties.ReadOnly = true;
        _resultMemo.Properties.ScrollBars = ScrollBars.Vertical;
        _resultMemo.Properties.NullValuePrompt = "Öneri burada görüntülenecek...";

        root.Controls.Add(title, 0, 0);
        root.Controls.Add(inputs, 0, 1);
        root.Controls.Add(actions, 0, 2);
        root.Controls.Add(resultLabel, 0, 3);
        Controls.Add(root);

        var resultContainer = new PanelControl
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 32, 0, 0),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };
        resultContainer.Controls.Add(_resultMemo);
        root.Controls.Remove(resultLabel);
        root.RowStyles.Clear();
        root.RowCount = 5;
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(resultLabel, 0, 3);
        root.Controls.Add(resultContainer, 0, 4);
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

    private static void AddInputRow(TableLayoutPanel table, int row, string labelText, Control editor)
    {
        var label = new LabelControl
        {
            Text = labelText,
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 34
        };
        editor.Margin = new Padding(4, 3, 0, 3);
        table.Controls.Add(label, 0, row);
        table.Controls.Add(editor, 1, row);
    }

    private static SpinEdit CreateDecimalSpinEdit(decimal minValue, decimal maxValue, decimal value)
    {
        var edit = new SpinEdit { Value = value, Dock = DockStyle.Fill };
        edit.Properties.IsFloatValue = true;
        edit.Properties.MinValue = minValue;
        edit.Properties.MaxValue = maxValue;
        edit.Properties.Increment = 0.5m;
        edit.Properties.Mask.EditMask = "n1";
        return edit;
    }
}
