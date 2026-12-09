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
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(520, 440);

        var panel = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };

        _categoryCombo.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _categoryCombo.Properties.Items.AddRange(_categories.Select(category => category.Ad).ToArray());
        AddRow(panel, "Kategori", _categoryCombo, 20);
        AddRow(panel, "Ürün adı", _adEdit, 62);
        AddRow(panel, "Marka", _markaEdit, 104);
        AddRow(panel, "Beden", _bedenEdit, 146);
        AddRow(panel, "Renk", _renkEdit, 188);
        AddRow(panel, "Alış fiyatı", _alisFiyatiEdit, 230);
        AddRow(panel, "Satış fiyatı", _satisFiyatiEdit, 272);
        AddRow(panel, "Eklenecek miktar", _miktarEdit, 314);
        AddRow(panel, "Kritik stok eşiği", _kritikEsikEdit, 356);

        var saveButton = new SimpleButton { Text = "Kaydet", Location = new Point(290, 400), Size = new Size(100, 32) };
        var cancelButton = new SimpleButton { Text = "İptal", Location = new Point(400, 400), Size = new Size(100, 32), DialogResult = DialogResult.Cancel };
        saveButton.Click += (_, _) => SaveRequest();

        panel.Controls.AddRange([saveButton, cancelButton]);
        Controls.Add(panel);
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

    private static void AddRow(Control parent, string labelText, Control editor, int top)
    {
        var label = new LabelControl { Text = labelText, Location = new Point(24, top + 6), Width = 145 };
        editor.Location = new Point(175, top);
        editor.Size = new Size(325, 28);
        parent.Controls.Add(label);
        parent.Controls.Add(editor);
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
