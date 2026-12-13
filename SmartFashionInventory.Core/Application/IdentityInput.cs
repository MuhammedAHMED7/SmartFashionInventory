using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;

namespace SmartFashionInventory.Core.Application;

public static class IdentityInput
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static string? NormalizeUsername(string? value)
    {
        if (value is null || value.Length > 80)
            return null;

        string cleaned;
        try { cleaned = value.Trim().Normalize(NormalizationForm.FormKC); }
        catch (ArgumentException) { return null; }
        if (cleaned.Length is < 3 or > 80 || !cleaned.All(character => char.IsLetterOrDigit(character) || character is '_' or '.' or '-'))
            return null;

        return cleaned.ToUpper(Turkish);
    }

    public static bool ValidName(string? value) =>
        value is not null && value.Trim().Length is >= 2 and <= 160 && !value.Any(char.IsControl);

    public static bool ValidEmail(string? value) =>
        string.IsNullOrWhiteSpace(value) || (value.Length <= 254 && !value.Any(char.IsControl)
            && new EmailAddressAttribute().IsValid(value.Trim()));

    public static bool ValidNewPassword(string? value) =>
        value is { Length: >= 12 and <= 128 } && !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsControl);
}
