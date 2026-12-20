using System.Diagnostics;
using System.IO;
using System.Net.Http;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [WinFormsPostgresFact("DESKTOP")]
    [Trait("Phase", "14")]
    [Trait("Case", "V4-T14-01")]
    public async Task DesktopStartupRetriesAutomaticallyAndRetainsFirstRunOverTrustedHttps()
    {
        var (database, runtime) = await SetupFixtureAsync("DESKTOP");
        await using var storage = database;
        await using var server = await TestApi.StartAsync("Development", runtime, settings: ["--Gemini:ApiKey="]);
        using var transport = new DelayedTransport(server.CreateHandler());
        using var http = new HttpClient(transport, disposeHandler: false)
        {
            BaseAddress = server.HttpsAddress,
            Timeout = TimeSpan.FromSeconds(6),
            MaxResponseContentBufferSize = 16_384
        };
        var staff = new StaffApiClient(http);
        var evidence = Environment.GetEnvironmentVariable("SFI_PHASE14_EVIDENCE");
        await RunOnDesktopAsync(async () =>
        {
            var userDirectory = Path.Combine(Path.GetTempPath(), "sfi-desktop14-" + Guid.NewGuid().ToString("N"));
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(userDirectory));
            using var form = new ServerConnectionForm(new DesktopApiClient(http), staff);
            var watch = Stopwatch.StartNew();
            form.Show();
            await EventuallyAsync(() => Elements(form).OfType<ProgressBar>().Any(c => c.Visible), "startup indicator");
            await EvidenceAsync(evidence, "01-baslatiliyor", form);
            transport.Release();
            await EventuallyAsync(() => Button(form, "İlk Kurulum").Enabled, "setup available after secure first connection");
            Console.WriteLine($"Phase 14 startup to first-run entry including evidence capture: {watch.ElapsedMilliseconds} ms.");

            var text = Elements(form).Select(control => control.Text);
            Assert.DoesNotContain(text, value => value.Contains(server.HttpsAddress.Authority, StringComparison.OrdinalIgnoreCase) ||
                value.Contains("HTTPS", StringComparison.OrdinalIgnoreCase));
            Assert.False(Button(form, "Personel Girişi").Enabled);
            await EvidenceAsync(evidence, "02-ilk-kurulum-hazir", form);
            var checks = transport.ReadinessChecks;
            _ = form.BeginInvoke(() => Click(form, "İlk Kurulum"));
            await ClosePhase13DialogAsync("İlk Kurulum", dialog =>
            {
                Assert.Contains(Elements(dialog), field => field.AccessibleName == "Kurulum Kodu");
                dialog.Close();
                return Task.CompletedTask;
            });
            await EventuallyAsync(() => transport.ReadinessChecks > checks && Button(form, "İlk Kurulum").CanFocus,
                "setup cancellation returns to entry after rechecking the connection");

            await server.StopAsync();
            await form.RefreshStoreAsync();
            await EventuallyAsync(() => Elements(form).Any(c => c.Text == "Mağazaya şu anda ulaşılamıyor. Lütfen tekrar deneyin."), "manual retry during outage");
            Assert.Contains(Elements(form), control => control.AccessibleName == "Mağazaya şu anda ulaşılamıyor. Lütfen tekrar deneyin.");
            Assert.False(Button(form, "İlk Kurulum").Visible);
            Assert.True(Button(form, "Yeniden Dene").CanFocus);
            await EvidenceAsync(evidence, "03-yeniden-baglaniliyor", form);

            watch.Restart();
            await server.RestartAsync();
            await EventuallyAsync(() => Button(form, "İlk Kurulum").Enabled, "automatic reconnection restored setup");
            Console.WriteLine($"Phase 14 restart to usable first-run entry: {watch.ElapsedMilliseconds} ms.");

            var password = NewFixturePassword();
            using var scope = server.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<StaffIdentity>()
                .BootstrapAsync("Örnek Yönetici", "Desktop.Owner", password, password, default);
            await form.RefreshStoreAsync();
            await EventuallyAsync(() => Button(form, "Personel Girişi").Enabled && Button(form, "Yönetim Girişi").Enabled,
                "entry switches to existing-store login");
            Assert.False(Button(form, "İlk Kurulum").Visible);
            form.Size = form.MinimumSize;
            AssertButtonsFit(form);
            await EvidenceAsync(evidence, "04-magaza-hazir", form);
            checks = transport.ReadinessChecks;
            _ = form.BeginInvoke(() => Click(form, "Yönetim Girişi"));
            await ClosePhase13DialogAsync("Yönetim Girişi", dialog =>
            {
                Assert.Contains(Elements(dialog), field => field.AccessibleName == "Kullanıcı Adı");
                dialog.Close();
                return Task.CompletedTask;
            });
            await EventuallyAsync(() => transport.ReadinessChecks > checks && Button(form, "Personel Girişi").CanFocus,
                "login cancellation returns to entry after rechecking the connection");
        });
    }

    private sealed class DelayedTransport(HttpMessageHandler transport) : DelegatingHandler(transport)
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int _readinessChecks;
        internal int ReadinessChecks => Volatile.Read(ref _readinessChecks);

        internal void Release() => _gate.TrySetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            await _gate.Task.WaitAsync(stop).ConfigureAwait(false);
            if (request.RequestUri?.AbsolutePath == "/health/ready")
                Interlocked.Increment(ref _readinessChecks);
            return await base.SendAsync(request, stop).ConfigureAwait(false);
        }
    }
}
