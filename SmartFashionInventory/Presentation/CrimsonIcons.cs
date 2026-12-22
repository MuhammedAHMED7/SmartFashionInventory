using System.Text;
using DevExpress.Utils.Svg;

namespace SmartFashionInventory.Presentation;

// Original vector paths, authored for SmartFashionInventory.
internal static class CrimsonIcons
{
    private static readonly Dictionary<(string, int), SvgImage> Cache = new();

    internal static SvgImage Image(string icon, Color color)
    {
        var key = (icon, color.ToArgb());
        if (Cache.TryGetValue(key, out var image)) return image;
        var path = icon switch
        {
            "brand" => "M12 2a3 3 0 0 1 3 3c0 1.2-.7 2.1-1.8 2.8l-.2.2v1l9 6.1a2 2 0 0 1-1.1 3.7H3.1A2 2 0 0 1 2 15.1L11 9V8c0-.9.5-1.5 1.3-2 .5-.3.7-.6.7-1a1 1 0 1 0-2 0H9a3 3 0 0 1 3-3Zm0 9-9 5.9h18Z",
            "plus" => "M11 3h2v8h8v2h-8v8h-2v-8H3v-2h8Z",
            "next" => "M5 11h12l-5-5 1.5-1.5L21 12l-7.5 7.5L12 18l5-5H5Z",
            "money" => "M4 3h16v8h-2V5H6v4H4ZM2 11h20v10H2Zm2 2v6h16v-6Zm8 1a2 2 0 1 0 0 4 2 2 0 0 0 0-4Z",
            "sparkle" => "M10 3l2.6 7.4L20 13l-7.4 2.6L10 23l-2.6-7.4L0 13l7.4-2.6ZM19 1l1.2 3.8L24 6l-3.8 1.2L19 11l-1.2-3.8L14 6l3.8-1.2Z",
            "send" => "M2 3l21 9-21 9 2-8 10-1L4 11Zm3 3 1 3 11 3-11 3-1 3 14-6Z",
            "approval" => "M8 2h8v2h4v18H4V4h4Zm0 4H6v14h12V6h-2v2H8Zm2-2v2h4V4Zm-2 9 3 3 5-6 1.5 1.4L11 19l-4.5-4.6Z",
            "shirt" => "M7 3h2a3 3 0 0 0 6 0h2l6 4-3 5-2-1v10H6V11l-2 1-3-5Zm1 2L4 8l1 1 3-2v12h8V7l3 2 1-1-4-3a5 5 0 0 1-8 0Z",
            "dress" => "M8 2h2v3h4V2h2v5l-1 4 5 10H4l5-10-1-4Zm2 5 1 3h2l1-3Zm1 5-4 7h10l-4-7Z",
            "star" => "m12 1 3.4 7 7.6 1-5.5 5.5L19 22l-7-3.5L5 22l1.5-7.5L1 9l7.6-1Zm0 5-2 4-5 .7 3.6 3.5-.8 4.2L12 16l4.2 2.4-.8-4.2 3.6-3.5-5-.7Z",
            "home" => "M2 11 12 2l10 9h-3v10h-5v-6h-4v6H5V11Zm4-1h1v9h1v-6h8v6h1v-9h1l-6-5.3Z",
            "catalog" => "M3 3h8v8H3Zm10 0h8v8h-8ZM3 13h8v8H3Zm10 0h8v8h-8ZM5 5v4h4V5Zm10 0v4h4V5ZM5 15v4h4v-4Zm10 0v4h4v-4Z",
            "stock" => "m12 2 10 5v10l-10 5-10-5V7Zm0 2.2L5.3 7.5 12 11l6.7-3.5Zm-8 5v6.6l7 3.5v-6.5Zm16 0-7 3.6v6.5l7-3.5Z",
            "transfer" => "M3 8h14l-3-3 1.5-1.5L21 9l-5.5 5.5L14 13l3-3H3Zm4 4 1.5 1.5-3 3H21v2H5.5l3 3L7 23l-5.5-5.5Z",
            "purchase" => "M3 3h3l1.1 3H22l-2.8 9H8L4.7 5H3Zm5 5 1.4 5h8.3l1.5-5ZM9 17a2 2 0 1 0 0 4 2 2 0 0 0 0-4Zm9 0a2 2 0 1 0 0 4 2 2 0 0 0 0-4Z",
            "sale" => "M3 5h18v14H3Zm2 2v3h14V7Zm0 5v5h14v-5Zm2 2h5v1H7Z",
            "staff" => "M12 3a4 4 0 1 0 0 8 4 4 0 0 0 0-8Zm0 2a2 2 0 1 1 0 4 2 2 0 0 1 0-4Zm0 8c-5 0-8 2-8 6v2h16v-2c0-4-3-6-8-6Zm0 2c3.6 0 6 1.4 6 4H6c0-2.6 2.4-4 6-4Z",
            "reports" => "M3 3h2v16h16v2H3Zm4 10h3v4H7Zm5-4h3v8h-3Zm5-5h3v13h-3Z",
            "bell" => "M12 2a6 6 0 0 0-6 6v4l-3 4v2h18v-2l-3-4V8a6 6 0 0 0-6-6Zm0 2a4 4 0 0 1 4 4v4.7l2.3 3.3H5.7L8 12.7V8a4 4 0 0 1 4-4Zm-3 15h6a3 3 0 0 1-6 0Z",
            "settings" => "M3 5h18v2H3Zm0 6h18v2H3Zm0 6h18v2H3ZM7 3h3v6H7Zm8 6h3v6h-3Zm-7 6h3v6H8Z",
            "menu" => "M3 5h18v2H3Zm0 6h18v2H3Zm0 6h18v2H3Z",
            "assistant" => "M4 3h16a2 2 0 0 1 2 2v11a2 2 0 0 1-2 2h-9l-6 4v-4H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2Zm0 2v11h3v2.3l3.5-2.3H20V5Zm7 2 1 2.5 2.5 1-2.5 1L11 14l-1-2.5-2.5-1 2.5-1Z",
            "search" => "M10 3a7 7 0 1 0 4.2 12.6L20 21l1-1-5.4-5.8A7 7 0 0 0 10 3Zm0 2a5 5 0 1 1 0 10 5 5 0 0 1 0-10Z",
            "refresh" => "M20 4v6h-6l2.4-2.4A6 6 0 0 0 6.2 10H4.1a8 8 0 0 1 13.7-3.8L20 4Zm-16 16v-6h6l-2.4 2.4a6 6 0 0 0 10.2-2.4h2.1a8 8 0 0 1-13.7 3.8L4 20Z",
            "back" => "m10 4 1.5 1.5L6 11h15v2H6l5.5 5.5L10 20l-8-8Z",
            "moon" => "M13 2a10 10 0 1 0 9 13A9 9 0 0 1 13 2Zm-3 3a11 11 0 0 0 8.8 12A8 8 0 1 1 10 5Z",
            "sun" => "M12 6a6 6 0 1 0 0 12 6 6 0 0 0 0-12Zm0 2a4 4 0 1 1 0 8 4 4 0 0 1 0-8ZM11 1h2v3h-2Zm0 19h2v3h-2ZM1 11h3v2H1Zm19 0h3v2h-3Z",
            "logout" => "M3 3h11v2H5v14h9v2H3Zm11 6 1.4-1.4L21 13l-5.6 5.4L14 17l3-3H8v-2h9Z",
            "eye" => "M12 4c5.3 0 9.1 3.8 11 8-1.9 4.2-5.7 8-11 8S2.9 16.2 1 12C2.9 7.8 6.7 4 12 4Zm0 2c-4 0-7 2.8-8.8 6C5 15.2 8 18 12 18s7-2.8 8.8-6C19 8.8 16 6 12 6Zm0 2a4 4 0 1 0 0 8 4 4 0 0 0 0-8Z",
            "warning" => "M12 2 1 21h22Zm0 4.1L19.5 19h-15ZM11 9h2v5h-2Zm0 6.5h2v2h-2Z",
            "check" => "m3 12 2-2 4 4 10-10 2 2L9 18Z",
            "fit" => "M3 6h18v12H3Zm2 2v8h14V8Zm2 1h2v3H7Zm4 0h2v4h-2Zm4 0h2v3h-2Z",
            "grid" => "M3 4h18v16H3Zm2 2v3h14V6Zm0 5v2h14v-2Zm0 4v3h14v-3Z",
            _ => "M11 3h2v3h-2Zm0 5h2v13h-2Z"
        };
        var markup = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\"><path fill=\"#{color.R:X2}{color.G:X2}{color.B:X2}\" fill-rule=\"evenodd\" d=\"{path}\"/></svg>";
        using var stream = new System.IO.MemoryStream(Encoding.UTF8.GetBytes(markup));
        return Cache[key] = SvgImage.FromStream(stream);
    }
}
