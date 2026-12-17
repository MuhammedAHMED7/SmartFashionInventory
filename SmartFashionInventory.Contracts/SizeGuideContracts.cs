using System.Text.Json.Serialization;

namespace SmartFashionInventory.Contracts;

public static class AssistantCapabilities
{
    public const string SizeGuide = "size-guide";
    public const string SizeGuideTitle = "Yapay Zekâ Beden Rehberi";

    public static bool CanUseSizeGuide(StaffProfile profile) =>
        profile.Role.Code == "salesperson" && profile.Permissions.Contains(SalesPermissions.Sell) &&
        profile.Permissions.Contains(InventoryPermissions.CatalogRead) && profile.Permissions.Contains(InventoryPermissions.InventoryRead);
}

public enum SizeGuideFit { Slim = 1, Regular, Relaxed, Oversize }

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SizeGuideRequest(int LocationId, int CategoryId, string ProductType, int HeightCm, int WeightKg,
    int? ChestCm, int? WaistCm, int? HipCm, string? PreferredSize, SizeGuideFit Fit, bool Consent);

public sealed record SizeGuideFilter(int CategoryId, string Category, string ProductType);
public sealed record SizeGuideProduct(int ProductId, string Sku, string Name, string Size, string Color,
    long PriceKurus, int Available, bool HasImage);
public sealed record SizeGuideResponse(int LocationId, SizeGuideFit Fit, SizeGuideProduct? Recommendation,
    SizeGuideProduct[] Alternatives, string Explanation, string Evidence = "estimate");
