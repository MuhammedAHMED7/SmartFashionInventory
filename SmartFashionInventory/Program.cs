using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Configuration;
using SmartFashionInventory.Data;

namespace SmartFashionInventory;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);

        try
        {
            UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI);
        }
        catch
        {
            UserLookAndFeel.Default.SetSkinStyle(SkinStyle.Office2019Colorful);
        }

        var prepareDemo = args.Contains("--seed-only", StringComparer.OrdinalIgnoreCase);
        try
        {
            if (prepareDemo)
            {
                PrepareDevelopmentDatabase();
                return;
            }

            Application.Run(new LoginForm());
        }
        catch (AppConfigurationException ex)
        {
            XtraMessageBox.Show(ex.Message, "SmartFashionInventory", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch
        {
            var message = prepareDemo
                ? "Yerel test veritabanı hazırlanamadı. Test veritabanının erişilebilir olduğunu kontrol edin."
                : "Uygulama başlatılamadı. Yerel ayarları kontrol edip tekrar deneyin.";
            XtraMessageBox.Show(message, "SmartFashionInventory", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void PrepareDevelopmentDatabase()
    {
        using var dbContext = AppDbContext.CreateFromSettings(localDemoOnly: true);
        var username = AppSettings.EnvironmentValue("SMARTFASHIONINVENTORY_DEMO_USERNAME");
        var password = AppSettings.EnvironmentValue("SMARTFASHIONINVENTORY_DEMO_PASSWORD");
        if (username is null || password is null)
        {
            throw new AppConfigurationException(
                "Yerel örnek veri için demo kullanıcı adını ve şifresini ortam değişkenleriyle belirtin.");
        }

        dbContext.Database.Migrate();
        DatabaseSeeder.InitializeDevelopmentDemo(dbContext, username, password);
    }
}
