using DevExpress.XtraEditors;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

internal sealed class ServerConnectionForm : XtraForm
{
    private readonly DesktopApiClient _client;
    private readonly CancellationTokenSource _closing = new();
    private readonly LabelControl _status = new() { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly SimpleButton _checkButton = new() { Text = "Bağlantıyı Kontrol Et", AutoSize = true };

    public ServerConnectionForm(DesktopApiClient client)
    {
        _client = client;
        Text = "SmartFashionInventory - Sunucu Bağlantısı";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(390, 230);
        ClientSize = new Size(480, 260);
        AutoScaleMode = AutoScaleMode.Font;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), RowCount = 4, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new LabelControl
        {
            Text = "Sunucu Bağlantısı", Dock = DockStyle.Fill,
            Appearance = { Font = new Font("Segoe UI", 16, FontStyle.Bold) }
        });
        layout.Controls.Add(new LabelControl { Text = "Personel girişi henüz kullanıma açık değil.", Dock = DockStyle.Fill });
        layout.Controls.Add(_status);

        var exit = new SimpleButton { Text = "Çıkış", AutoSize = true };
        exit.Click += (_, _) => Close();
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        actions.Controls.Add(exit);
        actions.Controls.Add(_checkButton);
        layout.Controls.Add(actions);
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
        _status.Text = "Sunucu bağlantısı kontrol ediliyor…";
        try
        {
            var status = await _client.CheckAsync(_closing.Token);
            if (!IsDisposed && !_closing.IsCancellationRequested)
            {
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _closing.Cancel();
            _closing.Dispose();
        }

        base.Dispose(disposing);
    }
}
