using DevExpress.XtraEditors;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.Presentation;

namespace SmartFashionInventory;

internal sealed class ServerConnectionForm : CrimsonForm
{
    private readonly DesktopApiClient? _client;
    private readonly StaffApiClient? _staff;
    private bool _wasReady;
    private readonly SimpleButton _personnel = StaffUi.Button("Personel Girişi", primary: true);
    private readonly SimpleButton _management = StaffUi.Button("Yönetim Girişi");
    private readonly CancellationTokenSource _closing = new();
    private bool _closingDisposed;
    private readonly LabelControl _status = CrimsonTheme.Label("", CrimsonTheme.Strong);
    private readonly LabelControl _endpoint = CrimsonTheme.Label("HTTPS", CrimsonTheme.Strong);
    private readonly LabelControl _verification = CrimsonTheme.Label("", muted: true);
    private readonly SimpleButton _checkButton = StaffUi.Button("Bağlantıyı Kontrol Et");

    public ServerConnectionForm()
    {
        Text = "Sunucu Bağlantısı";
        StartPosition = FormStartPosition.CenterScreen;
        var layout = DesktopLayout.Entry(this, Text, "Giriş yapmadan önce güvenli sunucu bağlantısını denetleyin.",
            new Size(850, 450), new Size(700, 400));
        layout.Add(CrimsonTheme.Label("Sunucu adresi", CrimsonTheme.Caption, muted: true));
        layout.Add(_endpoint);
        layout.Add(_status);
        layout.Add(_verification);
        var entryActions = StaffUi.Actions(layout);
        var connectionActions = StaffUi.Actions(layout);
        var exit = StaffUi.Button("Çıkış");
        exit.Click += (_, _) => Close();
        connectionActions.Controls.Add(_checkButton);
        connectionActions.Controls.Add(exit);
        _personnel.Enabled = _management.Enabled = false;
        _personnel.Click += async (_, _) => await OpenLoginAsync(management: false);
        _management.Click += async (_, _) => await OpenLoginAsync(management: true);
        entryActions.Controls.Add(_personnel);
        entryActions.Controls.Add(_management);
        AcceptButton = _checkButton;
        CancelButton = exit;
    }

    public ServerConnectionForm(DesktopApiClient client, StaffApiClient staff) : this()
    {
        _client = client;
        _staff = staff;
        _endpoint.Text = client.Address.GetLeftPart(UriPartial.Authority);
        Shown += async (_, _) => await CheckAsync();
        _checkButton.Click += async (_, _) => await CheckAsync();
    }

    private async Task CheckAsync()
    {
        if (_client is null || !_checkButton.Enabled)
        {
            return;
        }

        _checkButton.Enabled = false;
        _personnel.Enabled = _management.Enabled = false;
        DesktopLayout.Status(_status, "Bağlanıyor…", Tone.Info);
        _verification.Text = "HTTPS bağlantısı ve sertifika denetleniyor.";
        try
        {
            var status = await _client.CheckAsync(_closing.Token);
            if (!IsDisposed && !_closing.IsCancellationRequested)
            {
                _personnel.Enabled = _management.Enabled = status == ServerConnectionStatus.Ready;
                _status.Text = status switch
                {
                    ServerConnectionStatus.Ready => "Sunucu bağlantısı hazır.",
                    ServerConnectionStatus.ServerNotReady => "Sunucuya ulaşıldı ancak hizmet henüz hazır değil.",
                    ServerConnectionStatus.CertificateError => "Sunucu sertifikası doğrulanamadı. Ağ yöneticinize başvurun.",
                    ServerConnectionStatus.UnexpectedResponse => "Sunucu yanıtı doğrulanamadı. Sunucu adresini kontrol edin.",
                    _ => _wasReady ? "Sunucuya ulaşılamıyor. Bağlantı kesildi." :
                        "Sunucuya ulaşılamıyor. Bağlantıyı ve sunucu adresini kontrol edin."
                };
                if (status == ServerConnectionStatus.Ready) _wasReady = true;
                CrimsonTheme.SetTone(_status, status == ServerConnectionStatus.Ready ? Tone.Success : Tone.Warning);
                _verification.Text = status switch
                {
                    ServerConnectionStatus.Ready => "HTTPS • Sertifika ve hizmet yanıtı doğrulandı.",
                    ServerConnectionStatus.CertificateError => "HTTPS • Sertifika doğrulaması başarısız.",
                    ServerConnectionStatus.ServerNotReady => "HTTPS • Güvenli bağlantı kuruldu. Hizmet bekleniyor.",
                    _ => "HTTPS • Bağlantı hazır değil."
                };
            }
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
            // The window is closing.
        }
        finally
        {
            if (!IsDisposed)
            {
                _checkButton.Enabled = true;
            }
        }
    }

    private async Task OpenLoginAsync(bool management)
    {
        if (_staff is null) return;
        using var login = new StaffLoginForm(_staff, management);
        if (login.ShowDialog(this) != DialogResult.OK || login.Profile is null)
            return;

        Hide();
        try
        {
            using var dashboard = new StaffDashboard(_staff, login.Profile, _client);
            dashboard.ShowDialog();
        }
        finally
        {
            try { await _staff.SignOutAsync(); }
            catch
            {
                if (!IsDisposed)
                    StaffUi.Note(this, "Yerel oturum kapatıldı. Sunucudaki oturum kapatma işlemi doğrulanamadı.");
            }

            if (!IsDisposed)
            {
                Show();
                await CheckAsync();
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_closingDisposed)
        {
            _closingDisposed = true;
            _closing.Cancel();
            _closing.Dispose();
        }

        base.Dispose(disposing);
    }
}
