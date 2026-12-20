using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Services;

internal sealed class StaffApiException(HttpStatusCode status, string message, string? code = null) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
    public string? Code { get; } = code;
}

internal sealed class StaffApiClient(HttpClient http, HttpClient? assistantHttp = null, TimeProvider? clock = null)
{
    private readonly SemaphoreSlim _sessionGate = new(1);
    private StaffSession? _session;

    public async Task<StaffProfile> SignInAsync(bool management, StaffLogin input)
    {
        var path = management ? "/auth/management/login" : "/auth/personnel/login";
        _session = await RequestAsync<StaffSession>(HttpMethod.Post, path, input, null)
            ?? throw new InvalidOperationException("Oturum yanıtı eksik.");
        return _session.Profile;
    }

    public async Task<RegistrationOptions> RegistrationOptionsAsync() =>
        await RequestAsync<RegistrationOptions>(HttpMethod.Get, "/auth/registration-options", null, null)
        ?? throw new InvalidOperationException("Kayıt seçenekleri alınamadı.");

    internal async Task<StoreStatus> StoreStatusAsync(CancellationToken stop) =>
        await RequestAsync<StoreStatus>(HttpMethod.Get, "/store/status", null, null, stop: stop)
        ?? throw new InvalidOperationException("Mağaza durumu alınamadı.");

    internal async Task<StoreBrand> StoreBrandAsync(CancellationToken stop) =>
        await RequestAsync<StoreBrand>(HttpMethod.Get, "/store/brand", null, null, stop: stop)
        ?? throw new InvalidOperationException("Mağaza bilgisi alınamadı.");

    internal async Task<ManagerRecovery> CompleteStoreAsync(CompleteStoreSetup setup) =>
        await RequestAsync<ManagerRecovery>(HttpMethod.Post, "/store/setup", setup, null)
        ?? throw new InvalidOperationException("Kurulum sonucu alınamadı.");

    public async Task RegisterAsync(RegisterEmployee input) =>
        await RequestAsync<object>(HttpMethod.Post, "/auth/registrations", input, null);

    public async Task<T> GetAsync<T>(string path) where T : class =>
        await AuthorizedAsync<T>(HttpMethod.Get, path, null) ?? throw new InvalidOperationException("Sunucu yanıtı eksik.");

    public async Task<T> PostAsync<T>(string path, object input) where T : class =>
        await AuthorizedAsync<T>(HttpMethod.Post, path, input) ?? throw new InvalidOperationException("Sunucu yanıtı eksik.");

    public async Task<T> CommandAsync<T>(HttpMethod method, string path, object input, Guid? key = null) where T : class =>
        await AuthorizedAsync<T>(method, path, input, key) ?? throw new InvalidOperationException("Sunucu yanıtı eksik.");

    public async Task SendAsync(HttpMethod method, string path, object input) =>
        await AuthorizedAsync<object>(method, path, input);

    public async Task SignOutAsync()
    {
        await _sessionGate.WaitAsync();
        try
        {
            if (_session is not null)
            {
                // Renew an expired access token before revoking the session, if the server is available.
                await EnsureFreshAsync();
                await RequestAsync<object>(HttpMethod.Post, "/auth/logout", null, _session?.AccessToken);
            }
        }
        catch (StaffApiException error) when (error.Status == HttpStatusCode.Unauthorized)
        {
            // The server has already invalidated the session.
        }
        finally
        {
            _session = null;
            _sessionGate.Release();
        }
    }

    public void ForgetSession() => _session = null;

    internal Uri NotificationAddress => new(http.BaseAddress ?? throw new InvalidOperationException("Sunucu adresi eksik."), "/hubs/notifications");

    internal async Task<string?> NotificationTokenAsync() => await AccessTokenAsync(default).ConfigureAwait(false);

    internal Task<RetailOptions> RetailOptionsAsync(CancellationToken stop) =>
        AssistantRequestAsync<RetailOptions>(HttpMethod.Get, "/assistant/retail/options", null, stop);

    internal Task<RetailAnswer> RetailReportAsync(RetailQuestion input, bool export, CancellationToken stop) =>
        AssistantRequestAsync<RetailAnswer>(HttpMethod.Post, export ? "/assistant/retail/export" : "/assistant/retail/report", input, stop);

    internal Task<SizeGuideFilter[]> SizeGuideOptionsAsync(int site, CancellationToken stop) =>
        AssistantRequestAsync<SizeGuideFilter[]>(HttpMethod.Get, $"/assistant/size-guide/options?locationId={site}", null, stop);

    internal Task<SizeGuideResponse> SizeGuideAsync(SizeGuideRequest input, CancellationToken stop) =>
        AssistantRequestAsync<SizeGuideResponse>(HttpMethod.Post, "/assistant/size-guide", input, stop);

    private async Task<T> AssistantRequestAsync<T>(HttpMethod method, string path, object? input, CancellationToken stop) where T : class
    {
        var token = await AccessTokenAsync(stop).ConfigureAwait(false);
        // Release the session gate before waiting for the external model through the central API.
        return await RequestAsync<T>(method, path, input, token, stop: stop, client: assistantHttp ?? http).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Asistan yanıtı eksik.");
    }

    private async Task<string> AccessTokenAsync(CancellationToken stop)
    {
        await _sessionGate.WaitAsync(stop).ConfigureAwait(false);
        try
        {
            await EnsureFreshAsync().ConfigureAwait(false);
            return _session!.AccessToken;
        }
        finally { _sessionGate.Release(); }
    }

    internal async Task<byte[]> DownloadReportAsync(string path)
    {
        if (!path.StartsWith("/reports/", StringComparison.Ordinal))
            throw new ArgumentException("Rapor adresi geçersiz.", nameof(path));
        var token = await NotificationTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            throw new StaffApiException(response.StatusCode, ErrorText(response.StatusCode));
        return await response.Content.ReadAsByteArrayAsync();
    }

    private async Task<T?> AuthorizedAsync<T>(HttpMethod method, string path, object? input, Guid? key = null) where T : class
    {
        await _sessionGate.WaitAsync();
        try
        {
            await EnsureFreshAsync();
            try
            {
                return await RequestAsync<T>(method, path, input, _session!.AccessToken, key);
            }
            catch (StaffApiException error) when (error.Status == HttpStatusCode.Unauthorized && error.Code != "invalid_credentials")
            {
                // This response is generated before the protected operation reaches a commit.
                await RenewAsync();
                return await RequestAsync<T>(method, path, input, _session!.AccessToken, key);
            }
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    private async Task EnsureFreshAsync()
    {
        if (_session is null)
            throw new StaffApiException(HttpStatusCode.Unauthorized, "Oturum kapalı. Yeniden giriş yapın.", "invalid_session");

        if (_session.AccessExpiresAt <= (clock ?? TimeProvider.System).GetUtcNow().AddSeconds(15))
            await RenewAsync();
    }

    private async Task RenewAsync()
    {
        var session = _session ?? throw new StaffApiException(HttpStatusCode.Unauthorized, "Oturum kapalı.", "invalid_session");
        try
        {
            _session = await RequestAsync<StaffSession>(HttpMethod.Post, "/auth/refresh", new RefreshStaffSession(session.RefreshToken), null)
                ?? throw new StaffApiException(HttpStatusCode.Unauthorized, "Oturum yenilenemedi.", "invalid_session");
        }
        catch
        {
            // A lost rotation response is ambiguous; the old refresh token must not be retried.
            _session = null;
            throw;
        }
    }

    private async Task<T?> RequestAsync<T>(HttpMethod method, string path, object? input, string? token, Guid? key = null,
        CancellationToken stop = default, HttpClient? client = null) where T : class
    {
        client ??= http;
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (input is not null)
            request.Content = JsonContent.Create(input);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (key is Guid requestKey)
            request.Headers.Add("Idempotency-Key", requestKey.ToString("D"));

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
        deadline.CancelAfter(client.Timeout);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode)
            {
                IdentityProblem? problem = null;
                if (response.Content.Headers.ContentType?.MediaType is "application/json" or "application/problem+json")
                {
                    try { problem = await response.Content.ReadFromJsonAsync<IdentityProblem>(deadline.Token); }
                    catch (JsonException) { }
                }

                throw new StaffApiException(response.StatusCode, problem?.Title ?? ErrorText(response.StatusCode), problem?.Code);
            }

            if (response.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.Accepted)
                return null;

            if (typeof(T) == typeof(StoreBrand) || typeof(T) == typeof(StoreDetails) || typeof(T) == typeof(RetailAnswer))
                await response.Content.LoadIntoBufferAsync(1_500_000, deadline.Token);
            return await response.Content.ReadFromJsonAsync<T>(deadline.Token);
        }
        catch (HttpRequestException)
        {
            throw new StaffApiException(HttpStatusCode.ServiceUnavailable, "Sunucuya güvenli bağlantı kurulamadı. Bağlantıyı kontrol edin.");
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            throw new StaffApiException(HttpStatusCode.RequestTimeout, "Sunucu yanıt süresi doldu.");
        }
        catch (JsonException)
        {
            throw new StaffApiException(HttpStatusCode.BadGateway, "Sunucu yanıtı doğrulanamadı.");
        }
    }

    private static string ErrorText(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => "Oturum geçersiz. Yeniden giriş yapın.",
        HttpStatusCode.Forbidden => "Bu işlem için yetkiniz yok.",
        HttpStatusCode.TooManyRequests => "Çok fazla deneme yapıldı. Biraz sonra yeniden deneyin.",
        _ => "İşlem tamamlanamadı. Lütfen yeniden deneyin."
    };
}
