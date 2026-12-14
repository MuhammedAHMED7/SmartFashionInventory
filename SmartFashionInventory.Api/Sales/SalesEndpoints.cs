using Microsoft.AspNetCore.Mvc;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Sales;

internal sealed class SalesQuery
{
    [FromQuery] public int? Page { get; set; }
    [FromQuery] public string? Q { get; set; }
    [FromQuery] public int? LocationId { get; set; }
    [FromQuery] public SaleStatus? Status { get; set; }
    [FromQuery] public ReturnStatus? ReturnState { get; set; }
}

internal static class SalesEndpoints
{
    internal static void MapSales(this WebApplication app)
    {
        var requests = app.MapGroup("/api/v1/sales/requests").RequireAuthorization();
        requests.MapGet("/", (HttpContext h, SalesService svc, [AsParameters] SalesQuery q, CancellationToken stop) =>
            svc.RequestsAsync(StaffEndpoints.Hash(h), q, stop));
        requests.MapGet("/locations", (HttpContext h, SalesService svc, CancellationToken stop) =>
            svc.LocationsAsync(StaffEndpoints.Hash(h), stop));
        requests.MapGet("/products", (HttpContext h, SalesService svc, int locationId, string? q, CancellationToken stop) =>
            svc.ProductsAsync(StaffEndpoints.Hash(h), locationId, q, stop));
        requests.MapGet("/{id:int}", (HttpContext h, SalesService svc, int id, CancellationToken stop) =>
            svc.RequestAsync(StaffEndpoints.Hash(h), id, stop));
        requests.MapPost("/", (HttpContext h, SalesService svc, SaveSaleRequest input, CancellationToken stop) =>
            svc.SaveDraftAsync(StaffEndpoints.Hash(h), Key(h), null, input, stop));
        requests.MapPut("/{id:int}", (HttpContext h, SalesService svc, int id, SaveSaleRequest input, CancellationToken stop) =>
            svc.SaveDraftAsync(StaffEndpoints.Hash(h), Key(h), id, input, stop));
        foreach (var (path, action) in new (string, SalesAction)[]
        {
            ("send", SalesAction.Send), ("confirm", SalesAction.Confirm), ("reject", SalesAction.Reject), ("cancel", SalesAction.Cancel)
        })
            requests.MapPost("/{id:int}/" + path, (HttpContext h, SalesService svc, int id, SaleCommand input, CancellationToken stop) =>
                svc.CheckoutAsync(StaffEndpoints.Hash(h), Key(h), id, action, input, stop));

        var sales = app.MapGroup("/api/v1/sales").RequireAuthorization();
        sales.MapGet("/{id:int}/receipt", (HttpContext h, SalesService svc, int id, CancellationToken stop) =>
            svc.ReceiptAsync(StaffEndpoints.Hash(h), id, stop));
        sales.MapGet("/returns", (HttpContext h, SalesService svc, [AsParameters] SalesQuery q, CancellationToken stop) =>
            svc.ReturnsAsync(StaffEndpoints.Hash(h), q, stop));
        sales.MapPost("/{id:int}/returns", (HttpContext h, SalesService svc, int id, OpenSaleReturn input, CancellationToken stop) =>
            svc.OpenReturnAsync(StaffEndpoints.Hash(h), Key(h), id, input, stop));
        sales.MapGet("/returns/{id:int}", (HttpContext h, SalesService svc, int id, CancellationToken stop) =>
            svc.ReturnAsync(StaffEndpoints.Hash(h), id, stop));
        foreach (var (path, action) in new (string, SalesAction)[]
        {
            ("recommend", SalesAction.RecommendReturn), ("approve", SalesAction.ApproveReturn), ("reject", SalesAction.RejectReturn)
        })
            sales.MapPost("/returns/{id:int}/" + path, (HttpContext h, SalesService svc, int id, SaleCommand input, CancellationToken stop) =>
                svc.DecideReturnAsync(StaffEndpoints.Hash(h), Key(h), id, action, input, stop));
    }

    private static Guid Key(HttpContext h) =>
        Guid.TryParseExact(h.Request.Headers["Idempotency-Key"].ToString(), "D", out var key) && key != Guid.Empty
            ? key : throw StaffFailure.Invalid("Geçerli Idempotency-Key gereklidir.");
}
