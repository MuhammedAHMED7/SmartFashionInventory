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
        _dbContext = AppDbContext.CreateFromDevelopmentSettings();
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "SmartFashionInventory - Satıcı Girişi";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(420, 280);

        var panel = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
        };

        var title = new LabelControl
        {
            Text = "SmartFashionInventory",
            Location = new Point(36, 24),
            Appearance = { Font = new Font("Segoe UI", 16, FontStyle.Bold) }
        };

        var subtitle = new LabelControl
        {
            Text = "Satıcı hesabınızla giriş yapın",
            Location = new Point(38, 58)
        };

        var kullaniciAdiLabel = new LabelControl { Text = "Kullanıcı adı", Location = new Point(38, 98) };
        _kullaniciAdiEdit.Location = new Point(150, 94);
        _kullaniciAdiEdit.Size = new Size(220, 28);
        _kullaniciAdiEdit.Properties.NullValuePrompt = "Kullanıcı adı";

        var sifreLabel = new LabelControl { Text = "Şifre", Location = new Point(38, 138) };
        _sifreEdit.Location = new Point(150, 134);
        _sifreEdit.Size = new Size(220, 28);
        _sifreEdit.Properties.PasswordChar = '●';
        _sifreEdit.Properties.NullValuePrompt = "Şifre";

        _girisButton.Text = "Giriş Yap";
        _girisButton.Location = new Point(150, 190);
        _girisButton.Size = new Size(105, 34);
        _girisButton.Appearance.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _girisButton.Click += async (_, _) => await GirisYapAsync();

        _cikisButton.Text = "Çıkış";
        _cikisButton.Location = new Point(265, 190);
        _cikisButton.Size = new Size(105, 34);
        _cikisButton.Click += (_, _) => Close();

        panel.Controls.AddRange([
            title,
            subtitle,
            kullaniciAdiLabel,
            _kullaniciAdiEdit,
            sifreLabel,
            _sifreEdit,
            _girisButton,
            _cikisButton
        ]);
        Controls.Add(panel);
        AcceptButton = _girisButton;
        CancelButton = _cikisButton;
    }

    private async Task GirisYapAsync()
    {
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
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, $"Giriş sırasında hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
