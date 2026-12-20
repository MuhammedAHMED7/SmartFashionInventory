using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Services;
using SmartFashionInventory.Presentation;

namespace SmartFashionInventory.IdentityUi;

internal sealed class StaffLoginForm : CrimsonForm
{
    private readonly StaffApiClient? _client;
    private readonly bool _management;
    private bool _signingIn;
    private readonly LabelControl _feedback = CrimsonTheme.Label("");

    public StaffLoginForm() : this(null, false) { }

    public StaffLoginForm(StaffApiClient? client, bool management, StaffLogin? showcase = null)
    {
        _client = client;
        _management = management;
        var layout = DesktopLayout.Entry(this, management ? "Yönetim Girişi" : "Personel Girişi",
            management ? "Mağaza yöneticisi hesabınızla giriş yapın." : "Çalışma alanınıza personel hesabınızla giriş yapın.",
            new Size(900, 512), new Size(690, 440));
        var username = StaffUi.Field(layout, "Kullanıcı Adı", max: 80);
        var password = StaffUi.Field(layout, "Şifre", password: true, max: 128);
        if (showcase is null) DesktopLayout.PasswordToggle(layout, password);
        else
        {
            username.Text = showcase.Username;
            username.ReadOnly = true;
            password.Properties.NullValuePrompt = "Korumalı demo hesabı";
            password.ReadOnly = true;
            layout.Add(CrimsonTheme.Label("Akademik demo · Örnek hesap", muted: true));
        }
        layout.Add(_feedback);
        var actions = StaffUi.Actions(layout);
        var enter = StaffUi.Button("Giriş Yap", primary: true);
        actions.Controls.Add(enter);
        enter.Click += async (_, _) => await LoginAsync(enter, username.Text, password, showcase);
        AcceptButton = enter;
        Shown += (_, _) => { if (showcase is null) username.Focus(); else enter.Focus(); };
        var recover = StaffUi.Button("Şifremi Unuttum");
        recover.Click += (_, _) => RecoveryHelp(this);
        if (showcase is null) actions.Controls.Add(recover);
        else recover.Dispose();
        if (!management && showcase is null)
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

    internal static void RecoveryHelp(Form parent) => StaffUi.Note(parent,
        "Personel hesabınız için mağaza yöneticinize başvurun.\n\n" +
        "Mağaza sahibiyseniz yetkili sunucu görevlisiyle hesap kurtarmayı başlatın. " +
        "Tek kullanımlık kurtarma kodunu ve yeni parolayı yalnızca güvenli yönetim ekranında kendiniz girin. Kodunuzu paylaşmayın.");

    public StaffProfile? Profile { get; private set; }

    private async Task LoginAsync(SimpleButton button, string username, TextEdit password, StaffLogin? showcase)
    {
        if (_client is null || _signingIn) return;
        if (string.IsNullOrWhiteSpace(username) || (showcase is null && password.Text.Length == 0))
        {
            DesktopLayout.Status(_feedback, "Kullanıcı adınızı ve şifrenizi girin.", Tone.Warning);
            if (!string.IsNullOrWhiteSpace(username)) password.Focus();
            return;
        }
        _signingIn = true;
        button.Enabled = false;
        DesktopLayout.Status(_feedback, "Giriş doğrulanıyor…", Tone.Info);
        try
        {
            Profile = await _client.SignInAsync(_management, showcase ?? new StaffLogin(username, password.Text));
        }
        catch (Exception error)
        {
            if (!IsDisposed) DesktopLayout.Status(_feedback, StaffUi.ErrorMessage(error), Tone.Danger);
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
        if (_client is null || _signingIn) return;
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
            if (!IsDisposed) DesktopLayout.Status(_feedback, StaffUi.ErrorMessage(error), Tone.Danger);
        }
        finally
        {
            if (!IsDisposed) button.Enabled = true;
        }
    }
}

internal sealed class StaffRegistrationForm : CrimsonForm
{
    public StaffRegistrationForm() : this(null, new RegistrationOptions([], [])) { }

    public StaffRegistrationForm(StaffApiClient? client, RegistrationOptions options)
    {
        var layout = DesktopLayout.Entry(this, "Kaydol", "Başvurunuz yönetici onayından sonra etkinleşir.",
            new Size(920, 724), new Size(720, 520));
        Text = "Personel Kaydı";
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

        DesktopLayout.PasswordToggle(layout, password, repeat);
        var feedback = CrimsonTheme.Label("");
        layout.Add(feedback);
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
            if (client is null || !send.Enabled) return;
            if (role.SelectedIndex < 0 || site.SelectedIndex < 0 || password.Text != repeat.Text)
            {
                DesktopLayout.Status(feedback, "Görevi ve çalışma konumunu seçin. Parolalar eşleşmelidir.", Tone.Warning);
                return;
            }

            send.Enabled = false;
            DesktopLayout.Status(feedback, "Başvuru gönderiliyor…", Tone.Info);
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
                if (!IsDisposed) DesktopLayout.Status(feedback, StaffUi.ErrorMessage(error), Tone.Danger);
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
