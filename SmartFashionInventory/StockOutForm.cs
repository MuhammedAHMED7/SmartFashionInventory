using DevExpress.XtraEditors;

namespace SmartFashionInventory;

public sealed class StockOutForm : XtraForm
{
    private readonly SpinEdit _miktarEdit = new();
    private readonly TextEdit _aciklamaEdit = new();

    public StockOutForm(string productName, int mevcutStok)
    {
        Text = "Stok Düş / Satış";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(420, 190);

        var panel = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };
        var productLabel = new LabelControl
        {
            Text = $"Ürün: {productName} (Mevcut: {mevcutStok})",
            Location = new Point(24, 20),
            AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None,
            Width = 370
        };
        var quantityLabel = new LabelControl { Text = "Çıkarılacak miktar", Location = new Point(24, 62), Width = 140 };
        _miktarEdit.Location = new Point(170, 58);
        _miktarEdit.Size = new Size(220, 28);
        _miktarEdit.Properties.IsFloatValue = false;
        _miktarEdit.Properties.MinValue = 1;
        _miktarEdit.Properties.MaxValue = mevcutStok;
        _miktarEdit.Value = 1;

        var descriptionLabel = new LabelControl { Text = "Açıklama", Location = new Point(24, 102), Width = 140 };
        _aciklamaEdit.Location = new Point(170, 98);
        _aciklamaEdit.Size = new Size(220, 28);
        _aciklamaEdit.Properties.NullValuePrompt = "Satış / stok çıkışı";

        var saveButton = new SimpleButton { Text = "Kaydet", Location = new Point(180, 142), Size = new Size(100, 32) };
        var cancelButton = new SimpleButton { Text = "İptal", Location = new Point(290, 142), Size = new Size(100, 32), DialogResult = DialogResult.Cancel };
        saveButton.Click += (_, _) =>
        {
            if (_miktarEdit.Value < 1 || _miktarEdit.Value > mevcutStok)
            {
                XtraMessageBox.Show(this, "Miktar mevcut stok aralığında olmalıdır.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
        };

        panel.Controls.AddRange([productLabel, quantityLabel, _miktarEdit, descriptionLabel, _aciklamaEdit, saveButton, cancelButton]);
        Controls.Add(panel);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
    }

    public int Miktar => (int)_miktarEdit.Value;

    public string? Aciklama => _aciklamaEdit.Text;
}
