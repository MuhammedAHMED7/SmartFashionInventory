using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using System.IO;

namespace SmartFashionInventory.Data;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var projectDirectory = Directory.GetCurrentDirectory();
        var settingsPath = Path.Combine(projectDirectory, "appsettings.Development.json");

        if (!File.Exists(settingsPath))
        {
            var nestedProjectDirectory = Path.Combine(projectDirectory, "SmartFashionInventory");
            if (File.Exists(Path.Combine(nestedProjectDirectory, "appsettings.Development.json")))
            {
                projectDirectory = nestedProjectDirectory;
            }
        }

        return AppDbContext.CreateFromDevelopmentSettings(projectDirectory);
    }
}
