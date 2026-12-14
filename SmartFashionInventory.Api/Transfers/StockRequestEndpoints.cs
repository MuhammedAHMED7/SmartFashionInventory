using Microsoft.AspNetCore.Mvc;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Transfers;

internal sealed class StockRequestQuery
{
    [FromQuery] public int? Page { get; set; }
    [FromQuery] public string? Q { get; set; }
    [FromQuery] public int? Site { get; set; }
    [FromQuery] public TransferStatus? Status { get; set; }
    [FromQuery] public bool? Mine { get; set; }
    [FromQuery] public bool? Transit { get; set; }
    [FromQuery] public bool? ReadyToShip { get; set; }
    [FromQuery] public bool? Closed { get; set; }
}

internal static class StockRequestEndpoints
{
    internal static void MapStockRequests(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/stock-requests").RequireAuthorization();
        group.MapGet("/", (HttpContext h, StockRequestService service, [AsParameters] StockRequestQuery query, CancellationToken stop) =>
            service.ListAsync(StaffEndpoints.Hash(h), query, stop));
        group.MapGet("/options", (HttpContext h, StockRequestService service, CancellationToken stop) =>
            service.OptionsAsync(StaffEndpoints.Hash(h), stop));
        group.MapGet("/products", (HttpContext h, StockRequestService service, int warehouseId, string? q, CancellationToken stop) =>
            service.ProductsAsync(StaffEndpoints.Hash(h), warehouseId, q, stop));
        group.MapGet("/{id:int}", (HttpContext h, StockRequestService service, int id, CancellationToken stop) =>
            service.DetailAsync(StaffEndpoints.Hash(h), id, stop));
        group.MapPost("/", (HttpContext h, StockRequestService service, OpenStockRequest input, CancellationToken stop) =>
            service.CreateAsync(StaffEndpoints.Hash(h), Key(h), input, stop));

        foreach (var (path, action) in new (string, TransferAction)[]
        {
            ("submit", TransferAction.Submit), ("decision", TransferAction.Decide), ("prepare", TransferAction.Prepare),
            ("shipments", TransferAction.Ship), ("receipts", TransferAction.Receive), ("cancel", TransferAction.Cancel),
            ("differences", TransferAction.ReportDifference), ("returns", TransferAction.ReturnToSource),
            ("write-offs", TransferAction.WriteOff), ("recommendations", TransferAction.Recommend)
        })
        {
            group.MapPost("/{id:int}/" + path,
                (HttpContext h, StockRequestService service, int id, StockRequestCommand input, CancellationToken stop) =>
                    service.CommandAsync(StaffEndpoints.Hash(h), id, Key(h), action, input, stop));
        }
    }

    private static Guid Key(HttpContext h) =>
        Guid.TryParseExact(h.Request.Headers["Idempotency-Key"].ToString(), "D", out var key) && key != Guid.Empty
            ? key : throw StaffFailure.Invalid("Geçerli Idempotency-Key gereklidir.");
}
