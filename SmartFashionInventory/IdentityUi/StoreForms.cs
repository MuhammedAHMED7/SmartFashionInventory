using System.IO;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;

namespace SmartFashionInventory.IdentityUi;

internal sealed class StoreSetupForm : CrimsonForm
{
    private static readonly string[] Steps =
        ["Kurulum Doğrulaması", "Mağaza Bilgileri", "Yönetici Hesabı", "Kurulumu Tamamla"];
    private readonly StaffApiClient? _client;
    private readonly Panel[] _pages = [new(), new(), new(), new(), new()];
    private readonly Panel _stage = new();
    private readonly LabelControl _step = CrimsonTheme.Label("", CrimsonTheme.Section);
    private readonly LabelControl _feedback = CrimsonTheme.Label("", muted: true);
    private readonly SimpleButton _back = StaffUi.Button("Geri");
    private readonly SimpleButton _next = StaffUi.Button("İleri", primary: true);
    private readonly SimpleButton _cancel = StaffUi.Button("Vazgeç");
    private readonly TextEdit _code;
    private readonly StoreFields _store;
    private readonly TextEdit _name;
    private readonly TextEdit _username;
    private readonly TextEdit _password;
    private readonly TextEdit _confirmation;
    private readonly LabelControl _review;
    private readonly TextEdit _recovery;
    private int _index;
    private bool _busy;

    public StoreSetupForm() : this(null) { }

    internal StoreSetupForm(StaffApiClient? client)
    {
        _client = client;
        var canvas = DesktopLayout.Entry(this, "Mağazanızı Kurun", "İşletmenizi kaydedin ve yönetici hesabınızı güvenle oluşturun.",
            new Size(920, 625), new Size(710, 430));
        Text = "İlk Kurulum";
        canvas.Add(_step);
        // Only the active page participates in keyboard navigation. Its fields scroll inside the step.
        canvas.Add(_stage);
        foreach (var page in _pages)
        {
            page.Dock = DockStyle.Fill;
            _stage.Controls.Add(page);
        }
        DpiChanged += (_, _) => FitStep();
        ClientSizeChanged += (_, _) => FitStep();

        var verify = SetupFields(_pages[0]);
        verify.Add(CrimsonTheme.Label("Kurulum yetkilisinden aldığınız tek kullanımlık kodu girin. Kod son adımda doğrulanır.", muted: true));
        _code = StaffUi.Field(verify, "Kurulum Kodu", password: true, max: 43);

        _store = new StoreFields(SetupFields(_pages[1]));

        var owner = SetupFields(_pages[2]);
        _name = StaffUi.Field(owner, "Ad Soyad");
        _username = StaffUi.Field(owner, "Kullanıcı Adı", max: 80);
        _password = StaffUi.Field(owner, "Şifre", password: true, max: 128);
        _confirmation = StaffUi.Field(owner, "Şifre Tekrar", password: true, max: 128);
        DesktopLayout.PasswordToggle(owner, _password, _confirmation);
        owner.Add(CrimsonTheme.Label("12–128 karakter. Uzun ve benzersiz bir parola kullanın.", muted: true));

        var finish = SetupFields(_pages[3]);
        _review = CrimsonTheme.Label("");
        finish.Add(_review);
        finish.Add(CrimsonTheme.Label("Bu hesap Mağaza Yöneticisi olur. Personel başvuruları kurulumdan sonra açılır.", muted: true));

        var success = SetupFields(_pages[4]);
        success.Add(CrimsonTheme.Label("Mağaza kurulumu başarıyla tamamlandı.", CrimsonTheme.Strong));
        success.Add(CrimsonTheme.Label("Kurtarma kodunu güvenli bir kasaya kaydedin. Kod bu ekranda bir kez gösterilir.", muted: true));
        _recovery = StaffUi.Field(success, "Kurtarma Kodu", password: true, max: 43);
        _recovery.Properties.ReadOnly = true;
        var reveal = new CheckEdit { Text = "Kurtarma kodunu göster", AccessibleName = "Kurtarma kodunu göster" };
        reveal.CheckedChanged += (_, _) => _recovery.Properties.UseSystemPasswordChar = !reveal.Checked;
        success.Add(reveal);

        canvas.Add(_feedback);
        canvas.Add(DesktopLayout.Rule());
        var nav = StaffUi.Actions(canvas);
        CrimsonTheme.WithButton(_next, true, "check");
        CrimsonTheme.WithButton(_back, icon: "back");
        nav.Controls.AddRange([_back, _next, _cancel]);
        _back.Click += (_, _) => ShowStep(_index - 1);
        _next.Click += async (_, _) => await NextAsync();
        _cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = _next;
        CancelButton = _cancel;
        Shown += (_, _) => _code.Focus();
        FormClosing += (_, e) => { if (_busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
        ShowStep(0);
    }

    private static TableLayoutPanel SetupFields(Panel page)
    {
        var fields = StaffUi.Layout(page);
        fields.Padding = Padding.Empty;
        return fields;
    }

    private void ShowStep(int step)
    {
        _index = step;
        FitStep();
        for (var i = 0; i < _pages.Length; i++)
            _pages[i].Visible = i == step;
        _pages[step].BringToFront();
        _step.Text = step < Steps.Length ? $"{step + 1} / {Steps.Length}  ·  {Steps[step]}" : "Kurulum Tamamlandı";
        _back.Enabled = step > 0 && step < Steps.Length;
        _next.Text = step switch { 3 => "Kurulumu Tamamla", 4 => "Yönetim Girişi", _ => "İleri" };
        _next.AccessibleName = _next.Text;
        _cancel.Visible = step < Steps.Length;
        DesktopLayout.Status(_feedback, "");
        if (step == 3) _review.Text = $"{_store.Value.Name} · Yönetici: {_username.Text.Trim()}";
        if (Visible)
        {
            if (step == 0) _code.Focus();
            else if (step == 1) _store.Focus();
            else if (step == 2) _name.Focus();
            else _next.Focus();
        }
    }

    private void FitStep()
    {
        var preferred = CrimsonTheme.Pixels(this, _index switch { 0 => 108, 1 => 338, 2 => 285, 3 => 130, _ => 204 });
        var reserved = CrimsonTheme.Pixels(this, 202);
        _stage.Height = Math.Min(preferred, Math.Max(CrimsonTheme.Pixels(this, 90), ClientSize.Height - reserved));
    }

    private async Task NextAsync()
    {
        if (_busy) return;
        if (_index == 4) { DialogResult = DialogResult.OK; return; }
        var error = _index switch
        {
            0 when _code.Text.Trim().Length != 43 => "Sunucudan aldığınız 43 karakterli kurulum kodunu girin.",
            1 when string.IsNullOrWhiteSpace(_store.Value.Name) => "Mağaza adı zorunludur.",
            2 when _name.Text.Trim().Length < 2 || _username.Text.Trim().Length < 3 => "Ad soyad ve kullanıcı adını kontrol edin.",
            2 when _password.Text.Length < 12 || _password.Text != _confirmation.Text => "Şifre en az 12 karakter olmalı ve tekrarıyla eşleşmelidir.",
            _ => null
        };
        if (error is not null) { DesktopLayout.Status(_feedback, error, Tone.Warning); return; }
        if (_index < 3) { ShowStep(_index + 1); return; }
        if (_client is null) return;

        _busy = true;
        _next.Enabled = _back.Enabled = _cancel.Enabled = false;
        DesktopLayout.Status(_feedback, "Kurulum tamamlanıyor…", Tone.Info);
        try
        {
            var recovery = await _client.CompleteStoreAsync(new(_code.Text.Trim(), _name.Text, _username.Text,
                _password.Text, _confirmation.Text, _store.Value));
            if (IsDisposed) return;
            _code.Text = _password.Text = _confirmation.Text = "";
            _recovery.Text = recovery.Code;
            DesktopAppearance.Current.SetCentralBrand(new(_store.Value.Name.Trim(), _store.Value.Logo));
            ShowStep(4);
        }
        catch (StaffApiException ex)
        {
            if (IsDisposed) return;
            if (ex.Code == "setup_code_invalid") { _code.Text = ""; ShowStep(0); }
            DesktopLayout.Status(_feedback, ex.Message, Tone.Warning);
        }
        catch (Exception)
        {
            if (!IsDisposed) DesktopLayout.Status(_feedback, "İşlem doğrulanamadı. Sunucu bağlantısını yeniden denetleyin.", Tone.Danger);
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                _next.Enabled = _cancel.Enabled = true;
                _back.Enabled = _index > 0 && _index < 4;
            }
        }
    }
}

internal sealed class StoreSettingsForm : CrimsonForm
{
    public StoreSettingsForm() : this(null) { }

    internal StoreSettingsForm(StaffApiClient? client)
    {
        Text = "Mağaza Ayarları";
        ClientSize = new Size(650, 555);
        MinimumSize = new Size(480, 420);
        StartPosition = FormStartPosition.CenterParent;
        var surface = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var host=Studio.Line(100);
        host.Padding=new Padding(14);
        Controls.Add(host);
        host.Controls.Add(surface,0,0);
        var preview=new Panel {Dock=DockStyle.Fill,Margin=new Padding(14,0,0,0)};
        CrimsonTheme.WithCard(preview);
        var brand=StaffUi.Layout(preview,themedScroll:true);
        var visual=new CollectionBanner {Height=CrimsonTheme.Pixels(this,168)};
        brand.Add(visual);
        var logo=new PictureBox {SizeMode=PictureBoxSizeMode.Zoom,Height=115,AccessibleName="Mağaza logosu"};
        logo.Disposed+=(_,_)=>logo.Image?.Dispose();
        brand.Add(logo);
        var name=CrimsonTheme.Label("",Studio.Display);
        var info=CrimsonTheme.Label("",CrimsonTheme.Body,true);
        brand.Add(name);
        brand.Add(DesktopLayout.Rule());
        brand.Add(info);
        void RefreshIdentity(StoreDetails store)
        {
            logo.Image?.Dispose();
            logo.Image=DesktopAppearance.OpenRemoteLogo(store.Logo);
            logo.Visible=logo.Image!=null;
            visual.Set(1,store.Name,"M A Ğ A Z A");
            name.Text="Mağaza kimliği";
            info.Text=string.Join("\n\n",new[]{store.Phone,store.Email,store.Address}.Where(t=>!string.IsNullOrWhiteSpace(t)));
        }
        Studio.Pair(host,surface,0,preview,37);
        CrimsonTheme.WithCard(surface);
        var layout = StaffUi.Layout(surface, themedScroll: true);
        StaffUi.Heading(layout, "Mağaza bilgileri");
        layout.Add(DesktopLayout.Rule());
        var fields = new StoreFields(layout);
        var status = CrimsonTheme.Label("");
        layout.Add(status);
        var actions = StaffUi.Actions(layout);
        var save = StaffUi.Button("Kaydet", primary: true);
        var close = StaffUi.Button("Kapat");
        close.DialogResult = DialogResult.Cancel;
        save.Enabled = false;
        actions.Controls.AddRange([save, close]);
        AcceptButton = save;
        CancelButton = close;
        if (client is null) return;

        var busy = false;
        FormClosing += (_, e) => { if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
        Shown += async (_, _) =>
        {
            DesktopLayout.Status(status, "Mağaza ayarları yükleniyor…", Tone.Info);
            try
            {
                var details = await client.GetAsync<StoreDetails>("/store/settings");
                if (IsDisposed) return;
                fields.Fill(details);
                RefreshIdentity(details);
                save.Enabled = true;
                DesktopLayout.Status(status, "");
            }
            catch (Exception error)
            {
                if (!IsDisposed) DesktopLayout.Status(status, StaffUi.ErrorMessage(error), Tone.Danger);
            }
        };
        save.Click += async (_, _) =>
        {
            busy = true;
            save.Enabled = close.Enabled = false;
            DesktopLayout.Status(status, "Mağaza ayarları kaydediliyor…", Tone.Info);
            try
            {
                var updated = await client.CommandAsync<StoreDetails>(System.Net.Http.HttpMethod.Put, "/store/settings", fields.Value);
                if (IsDisposed) return;
                fields.Fill(updated);
                RefreshIdentity(updated);
                DesktopAppearance.Current.SetCentralBrand(new(updated.Name, updated.Logo));
                DesktopLayout.Status(status, "Mağaza ayarları kaydedildi.", Tone.Success);
            }
            catch (Exception error)
            {
                if (!IsDisposed) DesktopLayout.Status(status, StaffUi.ErrorMessage(error), Tone.Danger);
            }
            finally
            {
                busy = false;
                if (!IsDisposed) save.Enabled = close.Enabled = true;
            }
        };
    }
}

internal sealed class StoreFields
{
    private readonly TextEdit _name;
    private readonly TextEdit _phone;
    private readonly TextEdit _email;
    private readonly TextEdit _address;
    private readonly LabelControl _logoState = CrimsonTheme.Label("Logo isteğe bağlıdır.", muted: true);
    private byte[]? _logo;
    private bool _remove;
    private int? _version;

    internal StoreFields(TableLayoutPanel layout)
    {
        _name = StaffUi.Field(layout, "Mağaza Adı", max: 48);
        _phone = StaffUi.Field(layout, "Telefon", max: 32);
        _email = StaffUi.Field(layout, "E-posta", max: 254);
        _address = StaffUi.Field(layout, "Adres", max: 400);
        layout.Add(_logoState);
        var actions = StaffUi.Actions(layout);
        var choose = StaffUi.Button("Mağaza Logosu Seç");
        var remove = StaffUi.Button("Logoyu Kaldır");
        choose.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Filter = "PNG / JPEG|*.png;*.jpg;*.jpeg", CheckFileExists = true };
            if (dialog.ShowDialog(layout.FindForm()) != DialogResult.OK) return;
            try
            {
                _logo = DesktopAppearance.PrepareLogo(dialog.FileName);
                _remove = false;
                DesktopLayout.Status(_logoState, "Yeni logo seçildi.", Tone.Success);
            }
            catch (Exception error) when (error is ArgumentException or IOException or InvalidOperationException or UnauthorizedAccessException)
            {
                DesktopLayout.Status(_logoState, "Logo okunamadı. En fazla 2048 × 2048 boyutunda PNG veya JPEG seçin.", Tone.Warning);
            }
        };
        remove.Click += (_, _) => { _logo = null; _remove = true; DesktopLayout.Status(_logoState, "Uygulama simgesi kullanılacak."); };
        actions.Controls.AddRange([choose, remove]);
    }

    internal SaveStoreDetails Value => new(_name.Text, _phone.Text, _email.Text, _address.Text, _logo, _remove, _version);
    internal void Focus() => _name.Focus();

    internal void Fill(StoreDetails details)
    {
        (_name.Text, _phone.Text, _email.Text, _address.Text) =
            (details.Name, details.Phone ?? "", details.Email ?? "", details.Address ?? "");
        (_logo, _remove, _version) = (null, false, details.Version);
        DesktopLayout.Status(_logoState, details.Logo is null ? "Uygulama simgesi kullanılıyor." : "Mağaza logosu kaydedildi.");
    }
}
