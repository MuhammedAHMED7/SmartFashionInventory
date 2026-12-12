using DevExpress.XtraEditors;
using SmartFashionInventory.Data;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

public sealed class LoginForm : XtraForm
{
    private readonly TextEdit _kullaniciAdiEdit = new();
    private readonly TextEdit _sifreEdit = new();
    private readonly SimpleButton _girisButton = new();
    private readonly SimpleButton _cikisButton = new();
    private readonly AppDbContext _dbContext;

    public LoginForm()
    {
        _dbContext = AppDbContext.CreateFromSettings();
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "SmartFashionInventory - Satıcı Girişi";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(360, 300);
        ClientSize = new Size(480, 360);
        AutoScaleMode = AutoScaleMode.Font;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(28),
            ColumnCount = 1,
            RowCount = 4,
            AutoScroll = true
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var title = new LabelControl
        {
            Text = "SmartFashionInventory",
            Dock = DockStyle.Fill,
            Height = 38,
            Appearance = { Font = new Font("Segoe UI", 16, FontStyle.Bold) }
        };
        var subtitle = new LabelControl
        {
            Text = "Satıcı hesabınızla giriş yapın",
            Dock = DockStyle.Fill,
            Height = 28,
            Appearance = { ForeColor = Color.DimGray }
        };

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(0, 18, 0, 12)
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _kullaniciAdiEdit.Dock = DockStyle.Fill;
        _kullaniciAdiEdit.Properties.NullValuePrompt = "Kullanıcı adı";
        _sifreEdit.Dock = DockStyle.Fill;
        _sifreEdit.Properties.PasswordChar = '●';
        _sifreEdit.Properties.NullValuePrompt = "Şifre";
        fields.Controls.Add(new LabelControl { Text = "Kullanıcı adı", Dock = DockStyle.Fill }, 0, 0);
        fields.Controls.Add(_kullaniciAdiEdit, 1, 0);
        fields.Controls.Add(new LabelControl { Text = "Şifre", Dock = DockStyle.Fill }, 0, 1);
        fields.Controls.Add(_sifreEdit, 1, 1);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = true,
            Padding = new Padding(0, 6, 0, 0)
        };
        _girisButton.Text = "Giriş Yap";
        _girisButton.Width = 110;
        _girisButton.Height = 34;
        _girisButton.Appearance.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _girisButton.Click += async (_, _) => await GirisYapAsync();
        _cikisButton.Text = "Çıkış";
        _cikisButton.Width = 90;
        _cikisButton.Height = 34;
        _cikisButton.Click += (_, _) => Close();
        buttons.Controls.Add(_girisButton);
        buttons.Controls.Add(_cikisButton);

        root.Controls.Add(title, 0, 0);
        root.Controls.Add(subtitle, 0, 1);
        root.Controls.Add(fields, 0, 2);
        root.Controls.Add(buttons, 0, 3);
        Controls.Add(root);
        AcceptButton = _girisButton;
        CancelButton = _cikisButton;
    }

    private async Task GirisYapAsync()
    {
        if (string.IsNullOrWhiteSpace(_kullaniciAdiEdit.Text) || string.IsNullOrWhiteSpace(_sifreEdit.Text))
        {
            XtraMessageBox.Show(this, "Kullanıcı adı ve şifre boş bırakılamaz.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            _girisButton.Enabled = false;
            var service = new InventoryService(_dbContext);
            var seller = await service.AuthenticateAsync(_kullaniciAdiEdit.Text, _sifreEdit.Text);

            if (seller is null)
            {
                XtraMessageBox.Show(this, "Kullanıcı adı veya şifre hatalı.", "Giriş başarısız", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _sifreEdit.Focus();
                return;
            }

            Hide();
            using var mainForm = new MainForm(seller);
            mainForm.ShowDialog(this);
            Close();
        }
        catch
        {
            XtraMessageBox.Show(this, "Giriş tamamlanamadı. Veritabanı bağlantısını kontrol edip tekrar deneyin.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _girisButton.Enabled = true;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dbContext.Dispose();
        }

        base.Dispose(disposing);
    }
}
