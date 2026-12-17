using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace SmartFashionInventory.Configuration;

internal static class AppSettings
{
    internal const string MachineKey = @"SOFTWARE\SmartFashionInventory\Desktop";

    public static Uri GetApiBaseAddress(bool managed = false)
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(MachineKey, writable: false);
            var configured = key?.GetValue("ApiBaseUrl");
            if (configured is not null || managed)
                return CreateAddress(configured as string);

            var developmentAddress = Environment.GetEnvironmentVariable("SFI_API_BASE_URL");
            if (!string.IsNullOrWhiteSpace(developmentAddress))
                return CreateAddress(developmentAddress);

            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SmartFashionInventory", "client.settings.local.json");
            using var file = File.OpenRead(path);
            if (file.Length > 4096) throw new AppConfigurationException();
            return CreateAddress(JsonSerializer.Deserialize<ClientSettings>(file)?.ApiBaseUrl);
        }
        catch (Exception ex) when (!managed && ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return CreateAddress("https://localhost:7147");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            throw new AppConfigurationException();
        }
    }

    private static Uri CreateAddress(string? address) =>
        Services.DesktopApiClient.TryParseBaseAddress(address, out var uri)
            ? uri
            : throw new AppConfigurationException();

    private sealed record ClientSettings(string ApiBaseUrl);
}

internal sealed class AppConfigurationException() :
    Exception("Mağaza bağlantısı bu cihazda yapılandırılamadı. Yetkili yöneticinize başvurun.");
