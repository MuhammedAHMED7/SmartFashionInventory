using System.Globalization;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Assistant;

internal static class SizeGuideInput
{
    internal static void Validate(SizeGuideRequest request)
    {
        if (request.LocationId < 1 || request.CategoryId < 1 || string.IsNullOrWhiteSpace(request.ProductType) ||
            request.ProductType.Length > 80 || request.ProductType.Any(char.IsControl))
            throw StaffFailure.Invalid("Satış konumu, kategori ve ürün türü seçin.");
        if (request.HeightCm is < 100 or > 230 || request.WeightKg is < 30 or > 250 ||
            request.ChestCm is < 45 or > 200 || request.WaistCm is < 40 or > 200 || request.HipCm is < 45 or > 200)
            throw StaffFailure.Invalid("Boy, kilo ve isteğe bağlı ölçüler geçerli aralıkta olmalıdır.");
        if (!Enum.IsDefined(request.Fit) || request.PreferredSize is { } preferred && SizeToken(preferred) is null)
            throw StaffFailure.Invalid("Geçerli bir kalıp veya beden tercihi seçin.");
        if (!request.Consent)
            throw new StaffFailure(400, "ai_consent_required", "Gemini’ye gönderim için onay verin.");
    }

    internal static FitInput ToProvider(SizeGuideRequest request)
    {
        var category = CatalogText.Key(request.ProductType);
        var garment = category switch
        {
            var x when x.Contains("PANTOLON", StringComparison.Ordinal) || x.Contains("ETEK", StringComparison.Ordinal) ||
                       x.Contains("ŞORT", StringComparison.Ordinal) => "bottom",
            var x when x.Contains("ELBİSE", StringComparison.Ordinal) || x.Contains("TULUM", StringComparison.Ordinal) => "dress",
            var x when x.Contains("CEKET", StringComparison.Ordinal) || x.Contains("MONT", StringComparison.Ordinal) => "outerwear",
            _ => "top"
        };
        return new FitInput(garment, request.Fit.ToString(), SizeToken(request.PreferredSize),
            Band(request.HeightCm, 10)!, Band(request.WeightKg, 15)!,
            garment != "bottom" ? Band(request.ChestCm, 10) : null,
            Band(request.WaistCm, 10), garment is "bottom" or "dress" ? Band(request.HipCm, 10) : null);
    }

    private static string? Band(int? value, int width)
    {
        if (value is null) return null;
        var low = value.Value / width * width;
        return string.Create(CultureInfo.InvariantCulture, $"{low}–{low + width - 1}");
    }

    internal static string? SizeToken(string? source)
    {
        if (source is not { Length: > 0 and <= 12 }) return null;
        var size = source.Trim().ToUpperInvariant();
        return size switch
        {
            "XXS" or "XS" or "S" or "M" or "L" or "XL" or "2XL" or "3XL" or "4XL" or "5XL" => size,
            "XXL" => "2XL", "XXXL" => "3XL", "XXXXL" => "4XL", "STD" or "STANDART" => "STD",
            _ when int.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out var eu) && eu is >= 20 and <= 72 =>
                eu.ToString(CultureInfo.InvariantCulture),
            _ => null
        };
    }
}
