using System.Globalization;
using System.Net.Http;
using DevExpress.XtraEditors;
using SmartFashionInventory.Configuration;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

internal static class Program
{
    internal static string WindowTitle(string title) =>
        System.Reflection.Assembly.GetEntryAssembly() == typeof(Program).Assembly
            ? $"{title}   ·   {typeof(Program).Assembly.GetName().Version?.ToString(3)}" : title;

    [STAThread]
    private static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.DefaultThreadCurrentCulture;
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);

        DesktopAppearance.Current.Load();
        DesktopAppearance.Current.SetCentralBrand(new(DesktopPreferences.ApplicationName, null));

        try
        {
            var showcase = args is ["--academic-demo"];
            var address = showcase ? new Uri("https://localhost:7247") :
                AppSettings.GetApiBaseAddress(args.Contains("--managed", StringComparer.Ordinal));
            using var transport = new HttpClientHandler { AllowAutoRedirect = false };
            using var httpClient = new HttpClient(transport, disposeHandler: false)
            {
                BaseAddress = address,
                Timeout = TimeSpan.FromSeconds(6),
                MaxResponseContentBufferSize = 16_384
            };
            using var assistantHttp = new HttpClient(transport, disposeHandler: false)
            {
                BaseAddress = address,
                Timeout = TimeSpan.FromSeconds(25),
                MaxResponseContentBufferSize = 16_384
            };
            using var desktop = new ServerConnectionForm(new DesktopApiClient(httpClient), new StaffApiClient(httpClient, assistantHttp));
            desktop.WindowState = FormWindowState.Maximized;
            using var store = showcase ? new ShowcaseSession() : null;
            if (store is not null) desktop.UseShowcase(store);
            Application.Run(desktop);
        }
        catch (AppConfigurationException ex)
        {
            XtraMessageBox.Show(ex.Message, "SmartFashionInventory", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch
        {
            XtraMessageBox.Show("Uygulama başlatılamadı. Sunucu ayarını kontrol edip tekrar deneyin.",
                "SmartFashionInventory", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
