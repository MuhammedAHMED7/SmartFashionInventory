using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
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
    private readonly SimpleButton _personnel = StaffUi.Button("Personel Girişi", primary: true);
    private readonly SimpleButton _management = StaffUi.Button("Yönetim Girişi");
    private readonly SimpleButton _setup = StaffUi.Button("İlk Kurulum", primary: true);
    private readonly LabelControl _status = CrimsonTheme.Label("Mağaza bağlantısı hazırlanıyor…", CrimsonTheme.Strong);
    private readonly LabelControl _detail = CrimsonTheme.Label("", muted: true);
    private readonly System.Windows.Forms.ProgressBar _loading = new()
    {
        AccessibleName = "Bağlantı denetleniyor",
        Style = ProgressBarStyle.Marquee,
        MarqueeAnimationSpeed = 28,
        Visible = false,
        TabStop = false
    };
    private readonly SimpleButton _checkButton = StaffUi.Button("Bağlantıyı Kontrol Et");
    private readonly ToolTip _tips = new();
    private bool _closed;
    private bool _busy;
    private bool _inDialog;
    private int _retryMs = InitialRetryMs;
    private string? _lastStoreState;
    private bool _loadBrand = true;

    public ServerConnectionForm()
    {
        var layout = DesktopLayout.Entry(this, "Sunucu Bağlantısı", "Mağazanıza bağlanıp çalışmaya başlayın.",
            new Size(880, 470), new Size(700, 400));
        StartPosition = FormStartPosition.CenterScreen;
        layout.Add(_status);
        layout.Add(_detail);
        layout.Add(_loading);
        var entryActions = StaffUi.Actions(layout);
        var connectionActions = StaffUi.Actions(layout);
        var exit = StaffUi.Button("Çıkış");
        exit.Click += (_, _) => Close();
        _checkButton.AccessibleDescription = "Mağaza bağlantısını yeniden denetler.";
        CrimsonTheme.WithButton(_setup, true, "settings");
        CrimsonTheme.WithButton(_checkButton, icon: "refresh");
        var theme = new SimpleButton
        {
            Size = new Size(CrimsonTheme.ActionHeight, CrimsonTheme.ActionHeight),
            Margin = new Padding(0, 0, CrimsonTheme.Gap, CrimsonTheme.Unit)
        };
        DesktopLayout.BindThemeButton(theme, this, _tips);
        connectionActions.Controls.AddRange([_checkButton, theme, exit]);
        entryActions.Controls.AddRange([_personnel, _management, _setup]);
        ApplyEntry(null);
        _personnel.Click += async (_, _) => await OpenLoginAsync(management: false);
        _management.Click += async (_, _) => await OpenLoginAsync(management: true);
        _setup.Click += async (_, _) => await OpenSetupAsync();
        AcceptButton = _checkButton;
        CancelButton = exit;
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

    private async Task CheckAsync(bool showProgress)
    {
        if (_client is null || _staff is null || _busy || _inDialog || _closed) return;

        _retry.Stop();
        _busy = true;
        _checkButton.Enabled = false;
        if (showProgress || _lastStoreState is null)
        {
            _loading.Visible = true;
            DesktopLayout.Status(_status, "Mağazaya bağlanılıyor…", Tone.Info);
            _detail.Text = "Bağlantı denetleniyor.";
        }

        var online = false;
        var closing = _closing.Token;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(closing);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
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
                DesktopAppearance.Current.SetCentralBrand(brand);
                _loadBrand = false;
            }

            online = true;
            ApplyEntry(state);
            var (title, detail, tone) = state switch
            {
                StoreSetupState.Ready => ("Sunucu bağlantısı hazır.", "Çalışma alanınıza giriş yapabilirsiniz.", Tone.Success),
                StoreSetupState.Required => ("Mağaza kurulumu henüz tamamlanmadı.", "Mağaza sahibi İlk Kurulum adımından devam edebilir.", Tone.Warning),
                StoreSetupState.RecoveryRequired => ("Mağaza yöneticisi doğrulanamadı.", "Yetkili yöneticinizle iletişime geçin.", Tone.Warning),
                _ => ("Mağaza durumu doğrulanamadı.", "Yetkili yöneticinizle iletişime geçin.", Tone.Warning)
            };
            DesktopLayout.Status(_status, title, tone);
            _detail.Text = detail;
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
        var (title, detail) = status switch
        {
            ServerConnectionStatus.ServerNotReady => ("Mağaza sistemi henüz hazır değil.", "Uygulama yeniden deneyecek. Bekleme uzarsa yöneticinize bildirin."),
            ServerConnectionStatus.CertificateError => ("Güvenli bağlantı doğrulanamadı.", "Bağlantı ayarını yetkili yöneticinizle kontrol edin."),
            ServerConnectionStatus.UnexpectedResponse => ("Mağaza bağlantısı doğrulanamadı.", "Sorun sürerse yetkili yöneticinize bildirin."),
            _ => ("Sunucuya ulaşılamıyor.", "Uygulama yeniden deneyecek. Dilerseniz bağlantıyı şimdi kontrol edin.")
        };
        DesktopLayout.Status(_status, title, Tone.Warning);
        _detail.Text = detail;
    }

    private void ApplyEntry(string? state)
    {
        _lastStoreState = state;
        _personnel.Enabled = _management.Enabled = state == StoreSetupState.Ready;
        _setup.Enabled = _setup.Visible = state == StoreSetupState.Required;
        AcceptButton = state switch { StoreSetupState.Ready => _personnel, StoreSetupState.Required => _setup, _ => _checkButton };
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
        if (_staff is null || _busy || _inDialog || _lastStoreState != StoreSetupState.Ready) return;
        _retry.Stop();
        _inDialog = true;
        try
        {
            using var login = new StaffLoginForm(_staff, management);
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
            _tips.Dispose();
            _closing.Cancel();
            _closing.Dispose();
        }
        base.Dispose(disposing);
    }
}
