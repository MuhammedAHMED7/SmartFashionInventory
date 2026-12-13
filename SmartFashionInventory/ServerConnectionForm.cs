using DevExpress.XtraEditors;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

internal sealed class ServerConnectionForm : XtraForm
{
    private readonly DesktopApiClient _client;
    private readonly StaffApiClient _staff;
    private readonly SimpleButton _personnel = StaffUi.Button("Personel Girişi", primary: true);
    private readonly SimpleButton _management = StaffUi.Button("Yönetim Girişi");
    private readonly CancellationTokenSource _closing = new();
    private bool _closingDisposed;
    private readonly LabelControl _status = new() { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly SimpleButton _checkButton = new() { Text = "Bağlantıyı Kontrol Et", AutoSize = true };

    public ServerConnectionForm(DesktopApiClient client, StaffApiClient staff)
    {
        _client = client;
        _staff = staff;
        Text = "SmartFashionInventory - Sunucu Bağlantısı";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(490, 230);
        ClientSize = new Size(630, 290);
        AutoScaleMode = AutoScaleMode.Font;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), RowCount = 5, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new LabelControl
        {
            Text = "Sunucu Bağlantısı", Dock = DockStyle.Fill,
            Appearance = { Font = new Font("Segoe UI", 16, FontStyle.Bold) }
        });
        layout.Controls.Add(new LabelControl { Text = "Giriş için sunucu bağlantısının hazır olması gerekir.", Dock = DockStyle.Fill });
        layout.Controls.Add(_status);

        var exit = new SimpleButton { Text = "Çıkış", AutoSize = true };
        exit.Click += (_, _) => Close();
        var entryActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        var connectionActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        connectionActions.Controls.Add(_checkButton);
        connectionActions.Controls.Add(exit);
        _personnel.Enabled = _management.Enabled = false;
        _personnel.Click += async (_, _) => await OpenLoginAsync(management: false);
        _management.Click += async (_, _) => await OpenLoginAsync(management: true);
        entryActions.Controls.Add(_personnel);
        entryActions.Controls.Add(_management);
        layout.Controls.Add(entryActions);
        layout.Controls.Add(connectionActions);
        Controls.Add(layout);
        AcceptButton = _checkButton;
        CancelButton = exit;
        Shown += async (_, _) => await CheckAsync();
        _checkButton.Click += async (_, _) => await CheckAsync();
    }

    private async Task CheckAsync()
    {
        if (!_checkButton.Enabled)
        {
            return;
        }

        _checkButton.Enabled = false;
        _personnel.Enabled = _management.Enabled = false;
        _status.Text = "Sunucu bağlantısı kontrol ediliyor…";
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
                    _ => "Sunucuya ulaşılamıyor. Bağlantıyı ve sunucu adresini kontrol edin."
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
        using var login = new StaffLoginForm(_staff, management);
        if (login.ShowDialog(this) != DialogResult.OK || login.Profile is null)
            return;

        Hide();
        try
        {
            using var dashboard = new StaffDashboard(_staff, login.Profile);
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
