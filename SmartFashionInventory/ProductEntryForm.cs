using DevExpress.XtraEditors;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

public sealed class ProductEntryForm : XtraForm
{
    private readonly IReadOnlyList<CategoryOption> _categories;
    private readonly ProductGridRow? _selectedProduct;
    private readonly ComboBoxEdit _categoryCombo = new();
    private readonly TextEdit _adEdit = new();
    private readonly TextEdit _markaEdit = new();
    private readonly TextEdit _bedenEdit = new();
    private readonly TextEdit _renkEdit = new();
    private readonly SpinEdit _alisFiyatiEdit = CreateDecimalSpinEdit();
    private readonly SpinEdit _satisFiyatiEdit = CreateDecimalSpinEdit();
    private readonly SpinEdit _miktarEdit = CreateIntegerSpinEdit();
    private readonly SpinEdit _kritikEsikEdit = CreateIntegerSpinEdit();

    public ProductEntryForm(IReadOnlyList<CategoryOption> categories, ProductGridRow? selectedProduct)
    {
        _categories = categories;
        _selectedProduct = selectedProduct;
        InitializeComponent();
    }

    public AddStockRequest? Request { get; private set; }

    private void InitializeComponent()
    {
        Text = _selectedProduct is null ? "Yeni Ürün / Stok Girişi" : "Seçili Ürüne Stok Ekle";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(400, 500);
        ClientSize = new Size(620, 590);
        AutoScaleMode = AutoScaleMode.Font;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            ColumnCount = 1,
            RowCount = 2,
            AutoScroll = true
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 9,
            AutoScroll = true
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < fields.RowCount; row++)
        {
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        _categoryCombo.Dock = DockStyle.Fill;
        _categoryCombo.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _categoryCombo.Properties.Items.AddRange(_categories.Select(category => category.Ad).ToArray());
        AddRow(fields, 0, "Kategori", _categoryCombo);
        AddRow(fields, 1, "Ürün adı", _adEdit);
        AddRow(fields, 2, "Marka", _markaEdit);
        AddRow(fields, 3, "Beden", _bedenEdit);
        AddRow(fields, 4, "Renk", _renkEdit);
        AddRow(fields, 5, "Alış fiyatı", _alisFiyatiEdit);
        AddRow(fields, 6, "Satış fiyatı", _satisFiyatiEdit);
        AddRow(fields, 7, "Eklenecek miktar", _miktarEdit);
        AddRow(fields, 8, "Kritik stok eşiği", _kritikEsikEdit);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = true,
            Padding = new Padding(0, 12, 0, 0)
        };
        var saveButton = new SimpleButton { Text = "Kaydet", Width = 105, Height = 34 };
        var cancelButton = new SimpleButton { Text = "İptal", Width = 95, Height = 34, DialogResult = DialogResult.Cancel };
        saveButton.Click += (_, _) => SaveRequest();
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);

        root.Controls.Add(fields, 0, 0);
        root.Controls.Add(buttons, 0, 1);
        Controls.Add(root);
        AcceptButton = saveButton;
        CancelButton = cancelButton;

        if (_selectedProduct is not null)
        {
            var selectedCategory = _categories.ToList().FindIndex(category => category.Ad == _selectedProduct.Kategori);
            _categoryCombo.SelectedIndex = selectedCategory;
            _adEdit.Text = _selectedProduct.UrunAdi;
            _markaEdit.Text = _selectedProduct.Marka;
            _bedenEdit.Text = _selectedProduct.Beden;
            _renkEdit.Text = _selectedProduct.Renk;
            _satisFiyatiEdit.Value = _selectedProduct.SatisFiyati;
            _kritikEsikEdit.Value = _selectedProduct.KritikStokEsigi;
            SetProductFieldsReadOnly(true);
            _miktarEdit.Value = 1;
            _miktarEdit.Focus();
        }
        else if (_categoryCombo.Properties.Items.Count > 0)
        {
            _categoryCombo.SelectedIndex = 0;
            _miktarEdit.Value = 1;
        }
    }

    private void SaveRequest()
    {
        if (_categoryCombo.SelectedIndex < 0)
        {
            XtraMessageBox.Show(this, "Kategori seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(_adEdit.Text) ||
            string.IsNullOrWhiteSpace(_markaEdit.Text) ||
            string.IsNullOrWhiteSpace(_bedenEdit.Text) ||
            string.IsNullOrWhiteSpace(_renkEdit.Text))
        {
            XtraMessageBox.Show(this, "Ürün adı, marka, beden ve renk zorunludur.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var category = _categories[_categoryCombo.SelectedIndex];
        Request = new AddStockRequest(
            _selectedProduct?.Id,
            _adEdit.Text,
            _markaEdit.Text,
            category.Id,
            _bedenEdit.Text,
            _renkEdit.Text,
            _alisFiyatiEdit.Value,
            _satisFiyatiEdit.Value,
            (int)_miktarEdit.Value,
            (int)_kritikEsikEdit.Value);
        DialogResult = DialogResult.OK;
    }

    private void SetProductFieldsReadOnly(bool readOnly)
    {
        _categoryCombo.ReadOnly = readOnly;
        _adEdit.ReadOnly = readOnly;
        _markaEdit.ReadOnly = readOnly;
        _bedenEdit.ReadOnly = readOnly;
        _renkEdit.ReadOnly = readOnly;
        _satisFiyatiEdit.ReadOnly = readOnly;
        _kritikEsikEdit.ReadOnly = readOnly;
    }

    private static void AddRow(TableLayoutPanel table, int row, string labelText, Control editor)
    {
        var label = new LabelControl { Text = labelText, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, Height = 32 };
        editor.Dock = DockStyle.Fill;
        editor.Margin = new Padding(4, 3, 0, 3);
        table.Controls.Add(label, 0, row);
        table.Controls.Add(editor, 1, row);
    }

    private static SpinEdit CreateIntegerSpinEdit()
    {
        var edit = new SpinEdit();
        edit.Properties.IsFloatValue = false;
        edit.Properties.MinValue = 0;
        edit.Properties.MaxValue = int.MaxValue;
        return edit;
    }

    private static SpinEdit CreateDecimalSpinEdit()
    {
        var edit = new SpinEdit();
        edit.Properties.IsFloatValue = true;
        edit.Properties.MinValue = 0;
        edit.Properties.MaxValue = decimal.MaxValue;
        edit.Properties.Mask.EditMask = "n2";
        return edit;
    }
}
