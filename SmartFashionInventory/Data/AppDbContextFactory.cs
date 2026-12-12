using Microsoft.EntityFrameworkCore.Design;

namespace SmartFashionInventory.Data;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        return AppDbContext.CreateFromSettings();
    }
}
