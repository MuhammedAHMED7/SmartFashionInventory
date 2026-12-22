using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using static SmartFashionInventory.Api.Identity.StaffEndpoints;

namespace SmartFashionInventory.Api.Inventory;

internal sealed class ProductImageUpload;

internal static class CatalogEndpoints
{
    internal static void MapCatalogInventory(this WebApplication app)
    {
        var catalog = app.MapGroup("/api/v1/catalog").RequireAuthorization();
        catalog.MapGet("/options", (CatalogService svc, HttpContext http, CancellationToken stop) => svc.OptionsAsync(Hash(http), stop));
        catalog.MapGet("/categories", (int? locationId, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.CategoriesAsync(Hash(http), locationId, stop));
        catalog.MapGet("/variants", ([AsParameters] InventoryQuery q, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.ProductsAsync(Hash(http), q, stop));
        catalog.MapGet("/variants/{id:int}", (int id, int? locationId, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.ProductAsync(Hash(http), id, locationId, stop));
        catalog.MapPost("/variants", (SaveCatalogProduct dto, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.SaveProductAsync(Hash(http), null, dto, stop)).WithMetadata(new ProductImageUpload());
        catalog.MapPut("/variants/{id:int}", (int id, SaveCatalogProduct dto, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.SaveProductAsync(Hash(http), id, dto, stop)).WithMetadata(new ProductImageUpload());
        catalog.MapPut("/variants/{id:int}/status", (int id, SetCatalogStatus dto, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.ProductStatusAsync(Hash(http), id, dto, stop));
        catalog.MapPost("/lookups/{kind}", (string kind, SaveCatalogChoice dto, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.SaveChoiceAsync(Hash(http), kind, null, dto, stop));
        catalog.MapPut("/lookups/{kind}/{id:int}", (string kind, int id, SaveCatalogChoice dto, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.SaveChoiceAsync(Hash(http), kind, id, dto, stop));
        catalog.MapGet("/variants/{id:int}/cost", (int id, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.CostAsync(Hash(http), id, stop));
        foreach (var imageOnly in new[] { false, true })
        {
            catalog.MapDelete("/variants/{id:int}" + (imageOnly ? "/image" : ""), async (int id, uint version,
                CatalogService svc, HttpContext http, CancellationToken stop) =>
            {
                await svc.RemoveAsync(Hash(http), id, version, imageOnly, stop);
                return Results.NoContent();
            });
        }
        catalog.MapGet("/variants/{id:int}/image", (int id, int? locationId, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.ImageAsync(Hash(http), id, locationId, stop));
        catalog.MapPut("/variants/{id:int}/image", async (int id, ProductImagePayload dto, CatalogService svc, HttpContext http, CancellationToken stop) =>
        {
            await svc.SaveImageAsync(Hash(http), id, dto, stop);
            return Results.NoContent();
        }).WithMetadata(new ProductImageUpload());

        var inventory = app.MapGroup("/api/v1/inventory").RequireAuthorization();
        inventory.MapGet("/models", ([AsParameters] InventoryQuery q, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.ModelsAsync(Hash(http), q, stop));
        inventory.MapGet("/balances", ([AsParameters] InventoryQuery q, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.StocksAsync(Hash(http), q, stop));
        inventory.MapGet("/{locationId:int}/balances", (int locationId, [AsParameters] InventoryQuery q, CatalogService svc,
            HttpContext http, CancellationToken stop) =>
        {
            q.LocationId = locationId;
            return svc.StocksAsync(Hash(http), q, stop);
        });
        inventory.MapGet("/{locationId:int}/balances/{productId:int}", (int locationId, int productId, CatalogService svc,
            HttpContext http, CancellationToken stop) =>
            svc.BalanceAsync(Hash(http), productId, locationId, stop));
        inventory.MapPut("/{locationId:int}/balances/{productId:int}/threshold", (int locationId, int productId,
            SaveStockThreshold dto, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.ThresholdAsync(Hash(http), productId, locationId, dto, stop));
        inventory.MapGet("/movements", ([AsParameters] InventoryQuery q, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.MovementsAsync(Hash(http), q, stop));
        inventory.MapGet("/adjustments", ([AsParameters] InventoryQuery q, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.AdjustmentsAsync(Hash(http), q, stop));
        inventory.MapPost("/adjustments", (ProposeStockAdjustment dto, CatalogService svc, HttpContext http, CancellationToken stop) =>
            svc.ProposeAsync(Hash(http), RequestKey(http), dto, stop));
        inventory.MapPost("/adjustments/{id:int}/decision", (int id, DecideStockAdjustment dto, CatalogService svc,
            HttpContext http, CancellationToken stop) =>
            svc.DecideAsync(Hash(http), id, RequestKey(http), dto, stop));
    }

    private static Guid RequestKey(HttpContext context) =>
        Guid.TryParseExact(context.Request.Headers["Idempotency-Key"].ToString(), "D", out var key) && key != Guid.Empty
            ? key : throw StaffFailure.Invalid("Geçerli Idempotency-Key gereklidir.");
}
