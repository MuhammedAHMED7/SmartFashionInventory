using System.Text.RegularExpressions;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Assistant;

internal static class FitConversation
{
    // Specific names must win over their shorter forms. Only catalog names leave the server.
    private static readonly string[] Garments =
    [
        "Bol Pantolon", "Kot Pantolon", "Kargo Pantolon", "Chino Pantolon", "Eşofman Altı",
        "Polo Yaka Tişört", "Kapüşonlu Sweatshirt", "Sweatshirt", "Hırka", "Yelek", "Atlet",
        "Gömlek", "Tişört", "Ceket", "Kazak", "Mont", "Pantolon", "Etek", "Elbise", "Bluz", "Şort"
    ];

    private static string Fold(string value) => RetailTopics.Normalize(value)
        .Replace('ş','s').Replace('ı','i').Replace('ö','o').Replace('ü','u').Replace('ç','c').Replace('ğ','g');

    private static readonly (string Key, string Name)[] Names = Garments.Select(g => (Fold(g), g)).ToArray();

    internal static string? Garment(string q)
    {
        var tokens = Regex.Replace(Fold(q), @"[^a-z]+", " ").Trim();
        var words = Regex.Replace(tokens, @"\bt ?s(hir|or)t\b", "tisort")
            .Replace("pantolun", "pantolon").Replace("pantalon", "pantolon")
            .Replace("pantoln", "pantolon").Replace("pantlon", "pantolon")
            .Replace("hoodie", "kapusonlu sweatshirt").Replace("jean", "kot pantolon");
        return Names.FirstOrDefault(n => (" " + words).Contains(" " + n.Key, StringComparison.Ordinal)).Name;
    }

    internal static bool IsLower(string garment) => garment.EndsWith("Pantolon", StringComparison.Ordinal)
        || garment is "Etek" or "Şort" or "Eşofman Altı";
    internal static bool IsFit(string q) =>
        q.Contains("beden") && (q.Contains("boyum") || q.Contains("kilom") || q.Contains("göğüs")) ||
        q.Contains("beden") && new[] { "uygun","hangi beden","bedenim","giy","öner","kaç beden" }.Any(q.Contains)
        || Regex.IsMatch(q, @"[0-9]\s*(cm|kg|kilo)\b") && (q.Contains("boy") || q.Contains("kilo") || q.Contains("beden") || q.Contains("kg"));

    internal static bool FollowUp(string q) => Garment(q) != null ||
        Regex.IsMatch(Fold(q), @"\b(gogus|bel|boy|kilo)|\d\s*(kg|kilo)");

    internal static FitContext Parse(string q, FitContext? prior)
    {
        int? Read(string label, int? previous, int min, int max)
        {
            var hit = Regex.Match(q, $@"(?:{label})\p{{L}}*(?:\s+çevre\p{{L}}*)?\s*[:=]?\s*([0-9]{{2,3}})(?!\d)|\b([0-9]{{2,3}})\s*(?:cm\s*)?(?:{label})");
            var number = hit.Success ? int.Parse(hit.Groups[1].Success ? hit.Groups[1].Value : hit.Groups[2].Value) : previous;
            return number >= min && number <= max ? number : null;
        }
        q = q.Replace("gogus", "göğüs");
        var height = Read("boy", prior?.Height, 100, 240);
        if (!q.Contains("göğüs") && !q.Contains("bel") && height == null) height = Read("cm", null, 100, 240);
        return new(height, Read("kilo|kg", prior?.Weight, 30, 240),
            Garment(q) ?? Garments.FirstOrDefault(g => g == prior?.Garment),
            Read("göğüs", prior?.Chest, 50, 180), Read("bel", prior?.Waist, 45, 180));
    }
}
