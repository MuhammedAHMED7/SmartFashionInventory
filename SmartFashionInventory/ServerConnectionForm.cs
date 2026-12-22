using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Configuration;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

internal sealed class ServerConnectionForm : CrimsonForm
{
    private const int InitialRetryMs = 2_000;
    private const int MaxRetryMs = 30_000;
    private readonly DesktopApiClient? _client;
    private readonly StaffApiClient? _staff;
    private readonly System.Windows.Forms.Timer _retry = new();
    private readonly CancellationTokenSource _closing = new();
    private readonly EntryAction _personnel = new("Personel Girişi", EntryIcon.Person);
    private readonly EntryAction _management = new("Yönetim Girişi", EntryIcon.Shield);
    private readonly EntryAction _setup = new("İlk Kurulum", EntryIcon.Continue);
    private readonly LabelControl _status = CrimsonTheme.Label("Hazırlanıyor…", CrimsonTheme.Strong);
    private readonly LabelControl _detail = CrimsonTheme.Label("", muted: true);
    private readonly System.Windows.Forms.ProgressBar _loading = new()
    {
        AccessibleName = "Hazırlanıyor",
        Style = ProgressBarStyle.Marquee,
        MarqueeAnimationSpeed = 28,
        Visible = false,
        TabStop = false
    };
    private readonly EntryAction _checkButton = new("Yeniden Dene", EntryIcon.Continue);
    private readonly EntryAction _register = new("Kaydol");
    private readonly EntryAction _recover = new("Şifremi Unuttum");
    private readonly EntryScene _scene;
    private bool _closed;
    private bool _busy;
    private bool _inDialog;
    private int _retryMs = InitialRetryMs;
    private string? _lastStoreState;
    private bool _loadBrand = true;
    private ShowcaseSession? _showcase;
    private readonly ComboBoxEdit _demoRole = StaffUi.ChoiceEditor("Demo görevi");
    private readonly LabelControl _demoHint = CrimsonTheme.Label("Akademik demo · Bir görev seçin", CrimsonTheme.Strong);

    internal void UseShowcase(ShowcaseSession session)
    {
        _showcase = session;
        _scene.MoveAction(_personnel,500);
        StaffUi.Fill(_demoRole, ["Mağaza Yöneticisi", "Yönetici Yardımcısı", "Reyon Sorumlusu", "Satış Danışmanı",
            "Kasiyer", "Depo Sorumlusu", "Satın Alma Görevlisi"]);
        _demoRole.SelectedIndex = 0;
        _demoRole.SelectedIndexChanged += (_, _) => ApplyEntry(_lastStoreState);
        Text = "SmartFashionInventory Pro · Akademik Demo";
    }

    public ServerConnectionForm()
    {
        _scene = new EntryScene(this, "Hoş Geldiniz");
        Text = Program.WindowTitle("SmartFashionInventory Pro");
        StartPosition = FormStartPosition.CenterScreen;
        _scene.Place(_personnel,46,394,502,86);
        _scene.Place(_management,46,500,502,86);
        _scene.Place(_register,66,608,180,62);
        _scene.Place(_recover,254,608,301,62);
        _scene.Place(_status,34,365,526,95);
        _scene.Place(_detail,34,462,526,84);
        _scene.Place(_loading,85,490,424,9);
        _scene.Place(_setup,46,565,502,86);
        _scene.Place(_checkButton,46,565,502,86);
        _scene.Place(_demoHint,38,361,518,60);
        _scene.Place(_demoRole,46,426,502,64);
        _checkButton.AccessibleDescription = "Mağaza bağlantısını yeniden denetler.";

        _register.Click += async (_, _) => await RegisterAsync();
        _recover.Click += (_, _) => StaffLoginForm.RecoveryHelp(this);
        ApplyEntry(null);
        _personnel.Click += async (_, _) => await OpenLoginAsync(management: false);
        _management.Click += async (_, _) => await OpenLoginAsync(management: true);
        _setup.Click += async (_, _) => await OpenSetupAsync();
        AcceptButton = _checkButton;
    }

    public ServerConnectionForm(DesktopApiClient client, StaffApiClient staff) : this()
    {
        _client = client;
        _staff = staff;
        Shown += async (_, _) => await CheckAsync(showProgress: true);
        _checkButton.Click += async (_, _) => await CheckAsync(showProgress: true);
        _retry.Tick += async (_, _) =>
        {
            _retry.Stop();
            if (Visible) await CheckAsync(showProgress: false);
        };
    }

    private async Task RegisterAsync()
    {
        if (_staff is null || _inDialog || !_register.Enabled) return;
        _inDialog = true;
        _retry.Stop();
        try
        {
            var options = await _staff.RegistrationOptionsAsync();
            if (_closed) return;
            using var dialog = new StaffRegistrationForm(_staff, options);
            dialog.ShowDialog(this);
        }
        catch (Exception e) { if (!_closed) StaffUi.Note(this, StaffUi.ErrorMessage(e)); }
        finally
        {
            _inDialog = false;
            if (!_closed) await CheckAsync(false);
        }
    }

    internal Task RefreshStoreAsync() => CheckAsync(false);

    private async Task CheckAsync(bool showProgress)
    {
        if (_client is null || _staff is null || _busy || _inDialog || _closed) return;

        _retry.Stop();
        _busy = true;
        _checkButton.Enabled = false;
        if (showProgress || _lastStoreState is null && !_checkButton.Visible)
        {
            if (_lastStoreState != StoreSetupState.Ready) _loading.Visible = true;
            DesktopLayout.Status(_status, "Hazırlanıyor…", Tone.Info);
            _detail.Text = "";
        }

        var online = false;
        var closing = _closing.Token;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(closing);
        deadline.CancelAfter(TimeSpan.FromSeconds(_showcase is null ? 8 : 45));
        try
        {
            if (_showcase is not null) await _showcase.StartAsync(deadline.Token);
            var connection = await _client.CheckAsync(deadline.Token);
            if (closing.IsCancellationRequested) return;
            if (connection != ServerConnectionStatus.Ready)
            {
                ShowUnavailable(connection);
                return;
            }

            var state = (await _staff.StoreStatusAsync(deadline.Token)).State;
            if (closing.IsCancellationRequested) return;
            if (state == StoreSetupState.Ready && _loadBrand)
            {
                var brand = await _staff.StoreBrandAsync(deadline.Token);
                if (closing.IsCancellationRequested) return;
                if (_showcase is not null && brand.Name != "Atölye Moda · Demo")
                    throw new InvalidOperationException();
                DesktopAppearance.Current.SetCentralBrand(brand);
                _loadBrand = false;
            }

            online = true;
            ApplyEntry(state);
            var (title, detail, tone) = state switch
            {
                StoreSetupState.Ready => ("", "", Tone.Neutral),
                StoreSetupState.Required => ("Mağaza kurulumu henüz tamamlanmadı.", "Mağaza sahibi İlk Kurulum adımından devam edebilir.", Tone.Warning),
                StoreSetupState.RecoveryRequired => ("Mağaza yöneticisi doğrulanamadı.", "Yetkili yöneticinizle iletişime geçin.", Tone.Warning),
                _ => ("Mağaza durumu doğrulanamadı.", "Yetkili yöneticinizle iletişime geçin.", Tone.Warning)
            };
            DesktopLayout.Status(_status, title, tone);
            _detail.Text = detail;
            _status.Visible = _detail.Visible = title.Length > 0;
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested) { }
        catch (OperationCanceledException)
        {
            ShowUnavailable(ServerConnectionStatus.Unreachable);
        }
        catch (StaffApiException exception)
        {
            ShowUnavailable(exception.Code == "database_unavailable"
                ? ServerConnectionStatus.ServerNotReady : ServerConnectionStatus.Unreachable);
        }
        catch (InvalidOperationException)
        {
            ShowUnavailable(ServerConnectionStatus.UnexpectedResponse);
        }
        finally
        {
            _busy = false;
            if (!_closed)
            {
                _loading.Visible = false;
                _checkButton.Enabled = true;
                if (online) _retryMs = InitialRetryMs;
                _retry.Interval = online ? MaxRetryMs : _retryMs;
                if (!online) _retryMs = Math.Min(_retryMs * 2, MaxRetryMs);
                if (Visible && !_inDialog) _retry.Start();
            }
        }
    }

    private void ShowUnavailable(ServerConnectionStatus status)
    {
        if (_closed) return;
        _loadBrand = true;
        ApplyEntry(null);
        _status.Visible = true;
        _detail.Visible = false;
        _checkButton.Visible = true;
        DesktopLayout.Status(_status, "Mağazaya şu anda ulaşılamıyor. Lütfen tekrar deneyin.", Tone.Warning);
    }

    private void ApplyEntry(string? state)
    {
        _lastStoreState = state;
        var ready = state == StoreSetupState.Ready;
        _personnel.Enabled = _management.Enabled = _register.Enabled = _recover.Enabled = ready;
        _personnel.Visible = _management.Visible = _register.Visible = _recover.Visible = ready;
        _checkButton.Visible = false;
        _scene.Connected(ready);
        _setup.Enabled = _setup.Visible = state == StoreSetupState.Required && _showcase is null;
        _demoHint.Visible = _demoRole.Visible = ready && _showcase is not null;
        if (ready && _showcase is not null)
        {
            var owner = _demoRole.SelectedIndex == 0;
            _personnel.Enabled = _personnel.Visible = !owner;
            _management.Enabled = _management.Visible = owner;
            _register.Enabled = _recover.Enabled = false;
            _register.Visible = _recover.Visible = false;
        }
        if (ready && Visible && !(_personnel.Focused || _management.Focused || _register.Focused || _recover.Focused) && _busy && _loading.Visible) _personnel.Focus();
        AcceptButton = state switch { StoreSetupState.Ready => _showcase is not null && _demoRole.SelectedIndex == 0 ? _management : _personnel, StoreSetupState.Required => _setup, _ => _checkButton };
    }

    private async Task OpenSetupAsync()
    {
        if (_staff is null || _busy || _inDialog || !_setup.Enabled) return;
        _retry.Stop();
        _inDialog = true;
        bool completed;
        try
        {
            using var wizard = new StoreSetupForm(_staff);
            completed = wizard.ShowDialog(this) == DialogResult.OK;
        }
        finally { _inDialog = false; }

        if (_closed) return;
        await CheckAsync(showProgress: true);
        if (completed && _management.Enabled)
            await OpenLoginAsync(management: true);
    }

    private async Task OpenLoginAsync(bool management)
    {
        if (_staff is null || _inDialog || _lastStoreState != StoreSetupState.Ready) return;
        _retry.Stop();
        _inDialog = true;
        try
        {
            if (_showcase is not null && (management != (_demoRole.SelectedIndex == 0) || _demoRole.SelectedIndex < 0)) return;
            StaffLogin? account;
            try { account = _showcase?.Login(_demoRole.SelectedIndex); }
            catch (Exception) { StaffUi.Note(this, "Demo hesabı bu cihazda açılamadı. Lütfen yeniden deneyin."); return; }
            using var login = new StaffLoginForm(_staff, management, account);
            if (login.ShowDialog(this) != DialogResult.OK || login.Profile is null) return;

            try
            {
                Hide();
                using var dashboard = new StaffDashboard(_staff, login.Profile, _client);
                dashboard.ShowDialog();
            }
            finally
            {
                try { await _staff.SignOutAsync(); }
                catch
                {
                    if (!_closed)
                        StaffUi.Note(this, "Oturum bu cihazda kapatıldı. Bağlantı yeniden kurulunca tekrar giriş yapabilirsiniz.");
                }
            }
        }
        finally
        {
            _inDialog = false;
            if (!_closed)
            {
                if (!Visible) Show();
                _loadBrand = true;
                await CheckAsync(showProgress: true);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_closed)
        {
            _closed = true;
            _retry.Dispose();
            _closing.Cancel();
            _closing.Dispose();
        }
        base.Dispose(disposing);
    }
}
