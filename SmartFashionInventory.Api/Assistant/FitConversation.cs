using System.Text.RegularExpressions;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Assistant;

internal static class FitConversation
{
    private static readonly string[] Garments = ["Gömlek","Tişört","Ceket","Kazak","Mont","Pantolon","Etek","Elbise","Bluz"];
    private static string? Garment(string q) => Garments.FirstOrDefault(x => q.Contains(RetailTopics.Normalize(x)));
    internal static bool IsFit(string q) =>
        q.Contains("beden") && (q.Contains("boyum") || q.Contains("kilom") || q.Contains("göğüs")) ||
        q.Contains("beden") && new[] { "uygun","hangi beden","bedenim","giy","öner","kaç beden" }.Any(q.Contains)
        || Regex.IsMatch(q, @"[0-9]\s*(cm|kg|kilo)\b") && (q.Contains("boy") || q.Contains("kilo") || q.Contains("beden") || q.Contains("kg"));

    internal static bool FollowUp(string q) => Garment(q) != null || q.Contains("göğüs") || q.Contains("belim");

    internal static FitContext Parse(string q, FitContext? prior)
    {
        int? Read(string label, int? previous, int min, int max)
        {
            var hit = Regex.Match(q, $@"(?:{label})\w*\s*[:=]?\s*([0-9]{{2,3}})\b|\b([0-9]{{2,3}})\s*(?:cm\s*)?(?:{label})");
            var number = hit.Success ? int.Parse(hit.Groups[1].Success ? hit.Groups[1].Value : hit.Groups[2].Value) : previous;
            return number >= min && number <= max ? number : null;
        }
        var height = Read("boy", prior?.Height, 100, 240);
        if (!q.Contains("göğüs") && !q.Contains("bel") && height == null) height = Read("cm", null, 100, 240);
        return new(height, Read("kilo|kg", prior?.Weight, 30, 240),
            Garment(q) ?? Garments.FirstOrDefault(g => g == prior?.Garment),
            Read("göğüs", prior?.Chest, 50, 180), Read("bel", prior?.Waist, 45, 180));
    }
}
