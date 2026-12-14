using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Services;

public enum ServerConnectionStatus
{
    Ready,
    ServerNotReady,
    Unreachable,
    CertificateError,
    UnexpectedResponse
}

public sealed class DesktopApiClient
{
    private readonly HttpClient _httpClient;

    public DesktopApiClient(HttpClient httpClient)
    {
        if (!TryParseBaseAddress(httpClient.BaseAddress?.AbsoluteUri, out _))
        {
            throw new ArgumentException("Geçerli bir HTTPS sunucu adresi belirtin.", nameof(httpClient));
        }

        _httpClient = httpClient;
    }

    internal Uri Address => _httpClient.BaseAddress!;

    public static bool TryParseBaseAddress(string? value, [NotNullWhen(true)] out Uri? address)
    {
        if (Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var candidate) &&
            candidate.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(candidate.Host) &&
            string.IsNullOrEmpty(candidate.UserInfo) && string.IsNullOrEmpty(candidate.Query) &&
            string.IsNullOrEmpty(candidate.Fragment) && candidate.AbsolutePath == "/")
        {
            address = candidate;
            return true;
        }

        address = null;
        return false;
    }

    public async Task<ServerConnectionStatus> CheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync(ServiceHealth.ReadyPath, cancellationToken);
            if (response.StatusCode != HttpStatusCode.OK && response.StatusCode != HttpStatusCode.ServiceUnavailable)
            {
                return ServerConnectionStatus.UnexpectedResponse;
            }

            var health = await response.Content.ReadFromJsonAsync<ServiceHealth>(cancellationToken);
            return (response.StatusCode, health?.Status) switch
            {
                (HttpStatusCode.OK, ServiceHealth.Healthy) => ServerConnectionStatus.Ready,
                (HttpStatusCode.ServiceUnavailable, ServiceHealth.Unavailable) => ServerConnectionStatus.ServerNotReady,
                _ => ServerConnectionStatus.UnexpectedResponse
            };
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            return ServerConnectionStatus.CertificateError;
        }
        catch (HttpRequestException)
        {
            return ServerConnectionStatus.Unreachable;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ServerConnectionStatus.Unreachable;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return ServerConnectionStatus.UnexpectedResponse;
        }
    }
}
