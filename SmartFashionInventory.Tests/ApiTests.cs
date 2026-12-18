using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;
using SmartFashionInventory.Api;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed class ApiTests
{
    [Fact]
    public async Task AcademicLocalStartupRejectsRemoteDatabaseConfiguration()
    {
        await using var host = await TestApi.StartAsync("Development",
            database: "Host=example.invalid;Database=sfi_v3_dev_local;Username=fixture;SSL Mode=VerifyFull",
            settings: ["--AcademicLocalOnly=true", "--Notifications:WorkerEnabled=false"]);
        Assert.False(Assert.IsType<DatabaseConfiguration>(host.Services.GetService(typeof(DatabaseConfiguration))).IsConfigured);
        using var client = host.CreateClient();
        using var ready = await client.GetAsync(ServiceHealth.ReadyPath);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }

    [Fact]
    public async Task KestrelServesHealthAndDevelopmentOpenApiWithoutExposingInventory()
    {
        await using var server = await TestApi.StartAsync("Development");
        using var first = server.CreateClient();
        using var second = server.CreateClient();
        var firstProbe = first.GetFromJsonAsync<ServiceHealth>(ServiceHealth.LivePath);
        var secondProbe = second.GetFromJsonAsync<ServiceHealth>(ServiceHealth.LivePath);
        foreach (var reply in await Task.WhenAll(firstProbe, secondProbe))
        {
            Assert.Equal(ServiceHealth.Healthy, reply?.Status);
        }

        using var ready = await first.GetAsync(ServiceHealth.ReadyPath);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal(ServiceHealth.Unavailable, (await ready.Content.ReadFromJsonAsync<ServiceHealth>())?.Status);
        using var openApi = await first.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        Assert.Contains(ServiceHealth.ReadyPath, await openApi.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var inventory = await second.GetAsync("/api/v1/inventory");
        Assert.Equal(HttpStatusCode.NotFound, inventory.StatusCode);

        using var plainHttp = new HttpClient { BaseAddress = server.HttpAddress };
        using var insecure = await plainHttp.GetAsync(ServiceHealth.LivePath);
        Assert.Equal(HttpStatusCode.BadRequest, insecure.StatusCode);
    }

    [Fact]
    public async Task StaffClientBoundsTheResponseBodyReadAfterHeaders()
    {
        using var http = new HttpClient(new StalledBodyHandler())
        {
            BaseAddress = new Uri("https://localhost:7147"),
            Timeout = TimeSpan.FromMilliseconds(300)
        };

        var error = await Assert.ThrowsAsync<StaffApiException>(() => new StaffApiClient(http)
            .RegistrationOptionsAsync().WaitAsync(TimeSpan.FromSeconds(3)));

        Assert.Equal(HttpStatusCode.RequestTimeout, error.Status);
    }

    private sealed class StalledBodyHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new StalledBodyStream())
            });
    }

    private sealed class StalledBodyStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken stop = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stop);
            return 0;
        }
    }

    [Fact]
    public async Task DesktopReportsUnavailableServerAndHonorsTls()
    {
        await using var server = await TestApi.StartAsync("Production");
        using var untrusted = new HttpClient { BaseAddress = server.HttpsAddress };
        Assert.Equal(ServerConnectionStatus.CertificateError, await new DesktopApiClient(untrusted).CheckAsync());
        using var trusted = server.CreateClient();
        var desktop = new DesktopApiClient(trusted);
        Assert.Equal(ServerConnectionStatus.ServerNotReady, await desktop.CheckAsync());
        using var openApi = await trusted.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.NotFound, openApi.StatusCode);

        await server.StopAsync();
        Assert.Equal(ServerConnectionStatus.Unreachable, await desktop.CheckAsync());
    }
}

internal sealed class TestApi : IAsyncDisposable
{
    private readonly string _certificateFile;
    private readonly X509Certificate2 _certificate;
    private readonly Func<Uri?, WebApplication> _build;
    private WebApplication _app;

    private TestApi(string certificateFile, X509Certificate2 certificate, WebApplication app,
        Func<Uri?, WebApplication> build)
    {
        _certificateFile = certificateFile;
        _certificate = certificate;
        _app = app;
        _build = build;
        HttpsAddress = new Uri(app.Urls.Single(url => url.StartsWith("https:", StringComparison.Ordinal)));
        HttpAddress = new Uri(app.Urls.Single(url => url.StartsWith("http:", StringComparison.Ordinal)));
    }

    public Uri HttpsAddress { get; }
    public Uri HttpAddress { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<TestApi> StartAsync(string environment, string? database = null,
        TimeProvider? timeProvider = null, ILoggerProvider? logs = null, string[]? settings = null,
        Action<WebApplicationBuilder>? configure = null)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(1));
        var file = Path.Combine(Path.GetTempPath(), $"sfi-tls-{Guid.NewGuid():N}.pfx");
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        WebApplication? app = null;
        try
        {
            await File.WriteAllBytesAsync(file, certificate.Export(X509ContentType.Pkcs12, password));
            WebApplication Build(Uri? address) => ApiHost.Build(
            [
                $"--environment={environment}", $"--Kestrel:Certificates:Default:Path={file}",
                $"--Kestrel:Certificates:Default:Password={password}", $"--ConnectionStrings:InventoryV3={database}",
                $"--Kestrel:Endpoints:Https:Url={address?.GetLeftPart(UriPartial.Authority) ?? "https://127.0.0.1:0"}",
                "--Kestrel:Endpoints:Http:Url=http://127.0.0.1:0", .. settings ?? []
            ], timeProvider, logs, configure);
            app = Build(null);
            await app.StartAsync();
            return new TestApi(file, certificate, app, Build);
        }
        catch
        {
            if (app is not null)
            {
                await app.DisposeAsync();
            }

            certificate.Dispose();
            File.Delete(file);
            throw;
        }
    }

    public HttpClient CreateClient() => new(CreateHandler()) { BaseAddress = HttpsAddress, Timeout = TimeSpan.FromSeconds(8) };

    internal SocketsHttpHandler CreateHandler()
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck
        };
        policy.CustomTrustStore.Add(_certificate);
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
        handler.SslOptions.CertificateChainPolicy = policy;
        return handler;
    }

    public Task StopAsync() => _app.StopAsync();

    public async Task RestartAsync()
    {
        await _app.DisposeAsync();
        _app = _build(HttpsAddress);
        await _app.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _certificate.Dispose();
        File.Delete(_certificateFile);
    }
}
