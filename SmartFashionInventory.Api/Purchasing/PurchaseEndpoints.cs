using Microsoft.AspNetCore.Mvc;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Purchasing;

internal sealed class PurchaseQuery
{
    [FromQuery] public int? Page { get; set; }
    [FromQuery] public string? Q { get; set; }
    [FromQuery] public int? SupplierId { get; set; }
    [FromQuery] public int? WarehouseId { get; set; }
    [FromQuery] public bool? Active { get; set; }
    [FromQuery] public PurchaseStatus? Status { get; set; }
    [FromQuery] public bool? Deliveries { get; set; }
    [FromQuery] public bool? Received { get; set; }
    [FromQuery] public string? Sort { get; set; }
    [FromQuery] public bool? Desc { get; set; }
}

internal static class PurchaseEndpoints
{
    internal static void MapPurchasing(this WebApplication app)
    {
        var suppliers = app.MapGroup("/api/v1/suppliers").RequireAuthorization();
        suppliers.MapGet("/", (HttpContext h, PurchasingService service, [AsParameters] PurchaseQuery q, CancellationToken stop) =>
            service.SuppliersAsync(StaffEndpoints.Hash(h), q, stop));
        suppliers.MapGet("/{id:int}", (HttpContext h, PurchasingService service, int id, CancellationToken stop) =>
            service.SupplierAsync(StaffEndpoints.Hash(h), id, stop));
        suppliers.MapPost("/", (HttpContext h, PurchasingService service, SaveSupplier input, CancellationToken stop) =>
            service.SaveSupplierAsync(StaffEndpoints.Hash(h), null, input, stop));
        suppliers.MapPut("/{id:int}", (HttpContext h, PurchasingService service, int id, SaveSupplier input, CancellationToken stop) =>
            service.SaveSupplierAsync(StaffEndpoints.Hash(h), id, input, stop));

        var orders = app.MapGroup("/api/v1/purchase-orders").RequireAuthorization();
        orders.MapGet("/options", (HttpContext h, PurchasingService service, CancellationToken stop) =>
            service.OptionsAsync(StaffEndpoints.Hash(h), stop));
        orders.MapGet("/products", (HttpContext h, PurchasingService service, string? q, CancellationToken stop) =>
            service.ProductsAsync(StaffEndpoints.Hash(h), q, stop));
        orders.MapGet("/", (HttpContext h, PurchasingService service, [AsParameters] PurchaseQuery q, CancellationToken stop) =>
            service.ListAsync(StaffEndpoints.Hash(h), q, stop));
        orders.MapGet("/{id:int}", (HttpContext h, PurchasingService service, int id, CancellationToken stop) =>
            service.DetailAsync(StaffEndpoints.Hash(h), id, stop));
        orders.MapPost("/", (HttpContext h, PurchasingService service, SavePurchaseOrder input, CancellationToken stop) =>
            service.SaveDraftAsync(StaffEndpoints.Hash(h), Key(h), null, input, stop));
        orders.MapPut("/{id:int}", (HttpContext h, PurchasingService service, int id, SavePurchaseOrder input, CancellationToken stop) =>
            service.SaveDraftAsync(StaffEndpoints.Hash(h), Key(h), id, input, stop));

        foreach (var (path, action) in new (string, PurchaseAction)[]
        {
            ("submit", PurchaseAction.Submit), ("recommendations", PurchaseAction.Recommend),
            ("approve", PurchaseAction.Approve), ("reject", PurchaseAction.Reject), ("order", PurchaseAction.Order),
            ("receipts", PurchaseAction.Receive), ("differences", PurchaseAction.ReportDifference), ("cancel", PurchaseAction.Cancel)
        })
        {
            orders.MapPost("/{id:int}/" + path,
                (HttpContext h, PurchasingService service, int id, PurchaseOrderCommand cmd, CancellationToken stop) =>
                    service.CommandAsync(StaffEndpoints.Hash(h), Key(h), id, action, cmd, stop));
        }
    }

    private static Guid Key(HttpContext h) =>
        Guid.TryParseExact(h.Request.Headers["Idempotency-Key"].ToString(), "D", out var key) && key != Guid.Empty
            ? key : throw StaffFailure.Invalid("Geçerli Idempotency-Key gereklidir.");
}
