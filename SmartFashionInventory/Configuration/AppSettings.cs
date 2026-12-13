using System.IO;
using System.Text.Json;

namespace SmartFashionInventory.Configuration;

internal static class AppSettings
{
    public static Uri GetApiBaseAddress()
    {
        var configuredAddress = Environment.GetEnvironmentVariable("SFI_API_BASE_URL");
        if (!string.IsNullOrWhiteSpace(configuredAddress))
        {
            return CreateAddress(configuredAddress);
        }

        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartFashionInventory", "client.settings.local.json");
        try
        {
            using var file = File.OpenRead(path);
            var settings = JsonSerializer.Deserialize<ClientSettings>(file);
            return CreateAddress(settings?.ApiBaseUrl);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return CreateAddress("https://localhost:7147");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new AppConfigurationException("Sunucu ayarı okunamadı. İstemci ayar dosyasını kontrol edin.");
        }
    }

    private static Uri CreateAddress(string? address) =>
        Services.DesktopApiClient.TryParseBaseAddress(address, out var uri)
            ? uri
            : throw new AppConfigurationException("Geçerli bir HTTPS sunucu adresi belirtin.");

    private sealed record ClientSettings(string ApiBaseUrl);
}

internal sealed class AppConfigurationException(string message) : Exception(message);
