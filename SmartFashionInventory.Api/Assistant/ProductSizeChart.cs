using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Assistant;

internal sealed record MeasurementRange(int Min, int Max)
{
    internal bool Contains(int? value) => Min >= 30 && Max <= 250 && Min <= Max && value >= Min && value <= Max;
}

internal sealed class ProductSizeChart
{
    public MeasurementRange? Height { get; set; }
    public MeasurementRange? Chest { get; set; }
    public MeasurementRange? Waist { get; set; }
    public MeasurementRange? Hip { get; set; }

    internal bool Matches(SizeGuideRequest request) =>
        (Chest is not null || Waist is not null || Hip is not null || Height is not null) &&
        (Height is null || Height.Contains(request.HeightCm)) &&
        (Chest is null || Chest.Contains(request.ChestCm)) &&
        (Waist is null || Waist.Contains(request.WaistCm)) &&
        (Hip is null || Hip.Contains(request.HipCm));
}
