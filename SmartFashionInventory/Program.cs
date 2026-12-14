using System.Globalization;
using System.Net.Http;
using DevExpress.XtraEditors;
using SmartFashionInventory.Configuration;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;

namespace SmartFashionInventory;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.DefaultThreadCurrentCulture;
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);

        DesktopAppearance.Current.Load();

        try
        {
            using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            {
                BaseAddress = AppSettings.GetApiBaseAddress(),
                Timeout = TimeSpan.FromSeconds(6),
                MaxResponseContentBufferSize = 16_384
            };
            Application.Run(new ServerConnectionForm(new DesktopApiClient(httpClient), new StaffApiClient(httpClient)));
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
