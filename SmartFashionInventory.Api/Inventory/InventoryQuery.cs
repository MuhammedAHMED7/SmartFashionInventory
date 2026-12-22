using Microsoft.AspNetCore.Mvc;

namespace SmartFashionInventory.Api.Inventory;

internal class InventoryQuery
{
    [FromQuery] public string? Q { get; set; }
    [FromQuery] public int? LocationId { get; set; }
    [FromQuery] public int? ProductId { get; set; }
    [FromQuery] public string? StyleCode { get; set; }
    [FromQuery] public bool? ByStyle { get; set; }
    [FromQuery] public string? ProductType { get; set; }
    [FromQuery] public long? MinKurus { get; set; }
    [FromQuery] public long? MaxKurus { get; set; }
    [FromQuery] public int? CategoryId { get; set; }
    [FromQuery] public int? BrandId { get; set; }
    [FromQuery] public int? SizeId { get; set; }
    [FromQuery] public int? ColorId { get; set; }
    [FromQuery] public bool? Active { get; set; }
    [FromQuery] public bool? Low { get; set; }
    [FromQuery] public string? Sort { get; set; }
    [FromQuery] public bool? Desc { get; set; }
    [FromQuery] public int? Page { get; set; }
    [FromQuery] public int? PageSize { get; set; }
}
