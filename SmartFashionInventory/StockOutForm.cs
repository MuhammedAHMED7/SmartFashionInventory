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
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(380, 260);
        ClientSize = new Size(520, 300);
        AutoScaleMode = AutoScaleMode.Font;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            ColumnCount = 1,
            RowCount = 3,
            AutoScroll = true
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var productLabel = new LabelControl
        {
            Text = $"Ürün: {productName} (Mevcut stok: {mevcutStok})",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 34,
            Appearance = { Font = new Font("Segoe UI", 10, FontStyle.Bold) }
        };

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _miktarEdit.Dock = DockStyle.Fill;
        _miktarEdit.Properties.IsFloatValue = false;
        _miktarEdit.Properties.MinValue = 1;
        _miktarEdit.Properties.MaxValue = Math.Max(1, mevcutStok);
        _miktarEdit.Value = 1;
        _aciklamaEdit.Dock = DockStyle.Fill;
        _aciklamaEdit.Properties.NullValuePrompt = "Satış / stok çıkışı";
        fields.Controls.Add(new LabelControl { Text = "Çıkarılacak miktar", Dock = DockStyle.Fill }, 0, 0);
        fields.Controls.Add(_miktarEdit, 1, 0);
        fields.Controls.Add(new LabelControl { Text = "Açıklama", Dock = DockStyle.Fill }, 0, 1);
        fields.Controls.Add(_aciklamaEdit, 1, 1);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = true,
            Padding = new Padding(0, 12, 0, 0)
        };
        var saveButton = new SimpleButton { Text = "Kaydet", Width = 100, Height = 34 };
        var cancelButton = new SimpleButton { Text = "İptal", Width = 90, Height = 34, DialogResult = DialogResult.Cancel };
        saveButton.Click += (_, _) =>
        {
            if (_miktarEdit.Value < 1 || _miktarEdit.Value > mevcutStok)
            {
                XtraMessageBox.Show(this, "Miktar mevcut stok aralığında olmalıdır.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
        };
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);

        root.Controls.Add(productLabel, 0, 0);
        root.Controls.Add(fields, 0, 1);
        root.Controls.Add(buttons, 0, 2);
        Controls.Add(root);
        AcceptButton = saveButton;
        CancelButton = cancelButton;
    }

    public int Miktar => (int)_miktarEdit.Value;

    public string? Aciklama => _aciklamaEdit.Text;
}
