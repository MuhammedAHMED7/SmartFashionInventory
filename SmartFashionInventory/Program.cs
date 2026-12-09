using DevExpress.XtraEditors;
using DevExpress.LookAndFeel;
using SmartFashionInventory.Data;

namespace SmartFashionInventory;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI);
        }
        catch
        {
            UserLookAndFeel.Default.SetSkinStyle(SkinStyle.Office2019Colorful);
        }

        try
        {
            using var dbContext = AppDbContext.CreateFromDevelopmentSettings();
            DatabaseSeeder.Initialize(dbContext);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                $"Veritabanı hazırlanırken hata oluştu:\n{ex.Message}",
                "SmartFashionInventory",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        if (args.Contains("--seed-only", StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        Application.Run(new LoginForm());
    }
}
