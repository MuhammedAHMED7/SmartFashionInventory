using System.IO;
using System.Net;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace SmartFashionInventory.Configuration;

internal static class AppSettings
{
    public static IConfiguration LoadLocal()
    {
        var overridePath = EnvironmentValue("SMARTFASHIONINVENTORY_SETTINGS_FILE");
        var path = overridePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartFashionInventory",
            "settings.local.json");

        if (!Path.IsPathFullyQualified(path))
        {
            throw new AppConfigurationException("Yerel ayar dosyası için tam bir dosya yolu belirtin.");
        }

        try
        {
            return new ConfigurationBuilder()
                .AddJsonFile(path, optional: overridePath is null, reloadOnChange: false)
                .Build();
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new AppConfigurationException("Yerel ayar dosyası okunamadı. Dosya konumunu ve JSON biçimini kontrol edin.");
        }
    }

    public static string GetPostgresConnectionString(bool localDemoOnly)
    {
        var connectionString = EnvironmentValue("SMARTFASHIONINVENTORY_DB_CONNECTION")
            ?? LoadLocal().GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new AppConfigurationException(
                "Veritabanı ayarı eksik. Yerel ayar dosyasını veya SMARTFASHIONINVENTORY_DB_CONNECTION değişkenini yapılandırın.");
        }

        NpgsqlConnectionStringBuilder connection;
        try
        {
            connection = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            throw new AppConfigurationException("Veritabanı ayarı geçersiz. Bağlantı ayarlarını kontrol edin.");
        }

        if (string.IsNullOrWhiteSpace(connection.Host) || string.IsNullOrWhiteSpace(connection.Database))
        {
            throw new AppConfigurationException("Veritabanı ayarında sunucu ve veritabanı adı belirtilmelidir.");
        }

        var isLoopback = IPAddress.TryParse(connection.Host, out var address) && IPAddress.IsLoopback(address);
        if (localDemoOnly && !isLoopback)
        {
            throw new AppConfigurationException(
                "Örnek veri hazırlama yalnızca geri döngü adresindeki yerel test veritabanında kullanılabilir.");
        }

        if (!isLoopback)
        {
            if (connection.SslMode != SslMode.VerifyFull)
            {
                throw new AppConfigurationException("Uzak veritabanı için SSL Mode=VerifyFull ayarı gereklidir.");
            }

            connection.GssEncryptionMode = GssEncryptionMode.Disable;
        }

        return connection.ConnectionString;
    }

    public static string? EnvironmentValue(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}

internal sealed class AppConfigurationException(string message) : Exception(message);
