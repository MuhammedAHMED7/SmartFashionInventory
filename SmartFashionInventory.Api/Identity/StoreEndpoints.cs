using SmartFashionInventory.Api.Inventory;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Identity;

internal static class StoreEndpoints
{
    internal static void MapStoreSetup(this WebApplication app)
    {
        var store = app.MapGroup("/api/v1/store");
        store.MapGet("/status", (DatabaseConfiguration database, StaffIdentity identity, CancellationToken stop) =>
            database.IsConfigured ? identity.SetupStatusAsync(stop)
                : throw new StaffFailure(503, "database_unavailable", "Mağaza veritabanı henüz hazır değil."))
            .AllowAnonymous().RequireRateLimiting("staff-options");
        store.MapGet("/brand", (StaffIdentity identity, CancellationToken stop) => identity.ShopBrandAsync(stop))
            .AllowAnonymous().RequireRateLimiting("staff-options");
        store.MapPost("/setup", (CompleteStoreSetup input, StaffIdentity identity, CancellationToken stop) =>
            identity.CompleteSetupAsync(input, stop)).AllowAnonymous().RequireRateLimiting("store-setup")
            .WithMetadata(new ProductImageUpload());
        store.MapGet("/settings", (HttpContext context, StaffIdentity identity, CancellationToken stop) =>
            identity.ShopDetailsAsync(StaffEndpoints.Hash(context), stop)).RequireAuthorization();
        store.MapPut("/settings", (SaveStoreDetails input, HttpContext context, StaffIdentity identity, CancellationToken stop) =>
            identity.UpdateShopAsync(StaffEndpoints.Hash(context), input, stop)).RequireAuthorization()
            .RequireRateLimiting("staff-sensitive").WithMetadata(new ProductImageUpload());
    }
}
