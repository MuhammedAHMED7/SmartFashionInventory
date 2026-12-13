using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.IdentityUi;

internal sealed class StaffLoginForm : XtraForm
{
    private readonly StaffApiClient _client;
    private readonly bool _management;
    private bool _signingIn;

    public StaffLoginForm(StaffApiClient client, bool management)
    {
        _client = client;
        _management = management;
        Text = management ? "Yönetim Girişi" : "Personel Girişi";
        ClientSize = new Size(500, 340);
        StartPosition = FormStartPosition.CenterParent;
        var layout = StaffUi.Layout(this);
        StaffUi.Heading(layout, Text);
        var username = StaffUi.Field(layout, "Kullanıcı Adı", max: 80);
        var password = StaffUi.Field(layout, "Şifre", password: true, max: 128);
        var actions = StaffUi.Actions(layout);
        var enter = StaffUi.Button("Giriş Yap", primary: true);
        actions.Controls.Add(enter);
        enter.Click += async (_, _) => await LoginAsync(enter, username.Text, password);
        AcceptButton = enter;
        if (!management)
        {
            var register = StaffUi.Button("Kaydol");
            register.Click += async (_, _) => await OpenRegistrationAsync(register);
            actions.Controls.Add(register);
        }

        var back = StaffUi.Button("Geri");
        back.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(back);
        CancelButton = back;
        FormClosing += (_, args) =>
        {
            if (_signingIn && args.CloseReason == CloseReason.UserClosing)
                args.Cancel = true;
        };
    }

    public StaffProfile? Profile { get; private set; }

    private async Task LoginAsync(SimpleButton button, string username, TextEdit password)
    {
        _signingIn = true;
        button.Enabled = false;
        try
        {
            Profile = await _client.SignInAsync(_management, new StaffLogin(username, password.Text));
        }
        catch (Exception error)
        {
            if (!IsDisposed) StaffUi.Error(this, error);
        }
        finally
        {
            _signingIn = false;
            if (!IsDisposed)
            {
                password.Text = string.Empty;
                button.Enabled = true;
            }
        }

        if (!IsDisposed && Profile is not null)
            DialogResult = DialogResult.OK;
    }

    private async Task OpenRegistrationAsync(SimpleButton button)
    {
        if (_signingIn) return;
        button.Enabled = false;
        try
        {
            var options = await _client.RegistrationOptionsAsync();
            if (!IsDisposed)
            {
                using var form = new StaffRegistrationForm(_client, options);
                form.ShowDialog(this);
            }
        }
        catch (Exception error)
        {
            if (!IsDisposed) StaffUi.Error(this, error);
        }
        finally
        {
            if (!IsDisposed) button.Enabled = true;
        }
    }
}

internal sealed class StaffRegistrationForm : XtraForm
{
    public StaffRegistrationForm(StaffApiClient client, RegistrationOptions options)
    {
        Text = "Personel Kaydı";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(560, 560);
        MinimumSize = new Size(470, 420);
        var layout = StaffUi.Layout(this);
        StaffUi.Heading(layout, "Kaydol");
        var name = StaffUi.Field(layout, "Ad Soyad");
        var username = StaffUi.Field(layout, "Kullanıcı Adı", max: 80);
        var email = StaffUi.Field(layout, "İş E-postası (isteğe bağlı)", max: 254);
        var role = StaffUi.Choice(layout, "Görev Seçiniz");
        var site = StaffUi.Choice(layout, "Reyon / Çalışma Konumu");
        WorkLocation[] sites = [];
        var password = StaffUi.Field(layout, "Şifre", password: true, max: 128);
        var repeat = StaffUi.Field(layout, "Şifre Tekrarı", password: true, max: 128);
        StaffUi.Fill(role, options.Roles.Select(item => item.Name));
        role.SelectedIndexChanged += (_, _) =>
        {
            sites = role.SelectedIndex < 0 ? [] : options.Locations.Where(location =>
                StaffUi.CanWorkAt(options.Roles[role.SelectedIndex].Id, location)).ToArray();
            StaffUi.Fill(site, sites.Select(item => item.Name));
        };

        var actions = StaffUi.Actions(layout);
        var send = StaffUi.Button("Kaydol", primary: true);
        var login = StaffUi.Button("Giriş Yap");
        login.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(send);
        actions.Controls.Add(login);
        AcceptButton = send;
        CancelButton = login;
        send.Click += async (_, _) =>
        {
            if (role.SelectedIndex < 0 || site.SelectedIndex < 0 || password.Text != repeat.Text)
            {
                StaffUi.Note(this, "Görevi ve çalışma konumunu seçin. Parolalar eşleşmelidir.");
                return;
            }

            send.Enabled = false;
            try
            {
                var input = new RegisterEmployee(name.Text, username.Text, email.Text,
                    options.Roles[role.SelectedIndex].Id, sites[site.SelectedIndex].Id, password.Text, repeat.Text);
                await client.RegisterAsync(input);
                if (!IsDisposed)
                {
                    StaffUi.Note(this, "Başvurunuz alındı. Durum: Onay Bekliyor.");
                    DialogResult = DialogResult.OK;
                }
            }
            catch (Exception error)
            {
                if (!IsDisposed) StaffUi.Error(this, error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    password.Text = repeat.Text = string.Empty;
                    send.Enabled = true;
                }
            }
        };
    }
}
