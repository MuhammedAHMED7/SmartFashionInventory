using SmartFashionInventory.Entities;

namespace SmartFashionInventory.Services;

public sealed record GeminiGuideRequest(
    decimal BoyCm,
    decimal KiloKg,
    string HedefKategori,
    string? TercihNotu);

public sealed record GeminiGuideResult(bool Success, string Message)
{
    public static GeminiGuideResult Failure(string message) => new(false, message);

    public static GeminiGuideResult Succeeded(string message) => new(true, message);
}

public interface IGeminiGuideService
{
    Task<GeminiGuideResult> GetGuideAsync(
        GeminiGuideRequest request,
        CancellationToken cancellationToken = default);
}
