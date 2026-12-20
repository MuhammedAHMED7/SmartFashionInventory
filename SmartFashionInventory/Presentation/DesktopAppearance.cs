using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text.Json;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Presentation;

internal sealed record DesktopPreferences(string StoreName, bool Dark, bool Compact = false,
    bool LargeText = false, bool Toasts = true)
{
    public const string ApplicationName = "SmartFashionInventory";
    public static DesktopPreferences Default { get; } = new(ApplicationName, false);
}

internal sealed class DesktopAppearance(string directory)
{
    private const int MaxLogoBytes = 2 * 1024 * 1024;
    private readonly string _preferences = Path.Combine(directory, "appearance.json");
    private readonly string _logo = Path.Combine(directory, "store-logo.png");
    internal static DesktopAppearance Current { get; private set; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DesktopPreferences.ApplicationName, "desktop"));
    internal DesktopPreferences Preferences { get; private set; } = DesktopPreferences.Default;
    private StoreBrand? _central;
    internal string StoreName => _central?.Name ?? Preferences.StoreName;
    internal bool HasLogo => _central is { } brand ? brand.Logo is not null : File.Exists(_logo);

    internal void SetCentralBrand(StoreBrand brand)
    {
        if (_central?.Name == brand.Name && (_central.Logo ?? []).AsSpan().SequenceEqual(brand.Logo ?? []))
            return;
        _central = brand;
        BrandingChanged?.Invoke();
    }
    internal event Action? BrandingChanged;

    internal void Load()
    {
        try
        {
            if (new FileInfo(_preferences) is { Exists: true, Length: <= 4096 })
            {
                var loaded = JsonSerializer.Deserialize<DesktopPreferences>(File.ReadAllText(_preferences));
                if (loaded is not null)
                    Preferences = loaded with { StoreName = Normalize(loaded.StoreName) };
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { }
        CrimsonTheme.Apply(Preferences.Dark);
    }

    internal static IDisposable UseForTest(DesktopAppearance settings)
    {
        var previous = Current;
        Current = settings;
        settings.Load();
        return new Restore(previous);
    }

    internal void SetDark(bool dark) => Update(Preferences with { Dark = dark });

    internal void Update(DesktopPreferences preferences)
    {
        Save(preferences);
        CrimsonTheme.Apply(preferences.Dark);
    }

    internal void SetBrand(string name, string? logoFile, bool removeLogo)
    {
        using var normalized = logoFile is null ? null : CreateLogo(logoFile);
        Directory.CreateDirectory(directory);
        if (normalized is not null)
        {
            using var bytes = new MemoryStream();
            normalized.Save(bytes, ImageFormat.Png);
            WriteFile(_logo, bytes.ToArray());
        }
        else if (removeLogo) File.Delete(_logo);
        Save(Preferences with { StoreName = Normalize(name) });
        BrandingChanged?.Invoke();
    }

    internal Bitmap? OpenLogo()
    {
        if (_central is { } brand) return OpenRemoteLogo(brand.Logo);
        try { return HasLogo ? CreateLogo(_logo) : null; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        { return null; }
    }

    internal static Bitmap? OpenRemoteLogo(byte[]? bytes)
    {
        if (bytes is null) return null;
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using var source = Image.FromStream(stream, false, true);
            return new Bitmap(source);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    internal static byte[] PrepareLogo(string path)
    {
        using var image = CreateLogo(path);
        using var output = new MemoryStream();
        image.Save(output, ImageFormat.Png);
        return output.ToArray();
    }

    private void Save(DesktopPreferences preferences)
    {
        Directory.CreateDirectory(directory);
        WriteFile(_preferences, JsonSerializer.SerializeToUtf8Bytes(preferences));
        Preferences = preferences;
    }

    private static string Normalize(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > 48 || trimmed.Any(char.IsControl)
            ? DesktopPreferences.ApplicationName : trimmed;
    }

    private static Bitmap CreateLogo(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length is 0 or > MaxLogoBytes) throw new ArgumentException("Logo dosyası en çok 2 MB olmalıdır.");
        using var image = Image.FromStream(input, false, true);
        if (image.Width > 2048 || image.Height > 2048 ||
            image.RawFormat.Guid != ImageFormat.Png.Guid && image.RawFormat.Guid != ImageFormat.Jpeg.Guid)
            throw new ArgumentException("Logo, en fazla 2048 × 2048 piksel PNG veya JPEG olmalıdır.");
        var scale = Math.Min(1d, 512d / Math.Max(image.Width, image.Height));
        var result = new Bitmap(Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
        using var graphics = Graphics.FromImage(result);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(image, new Rectangle(Point.Empty, result.Size));
        return result;
    }

    private static void WriteFile(string path, byte[] data)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(temp, data); File.Move(temp, path, overwrite: true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private sealed class Restore(DesktopAppearance previous) : IDisposable
    {
        public void Dispose() { Current = previous; CrimsonTheme.Apply(previous.Preferences.Dark); }
    }
}

internal sealed class BrandMark : Panel
{
    private readonly SvgImageBox _vector = new() { Dock = DockStyle.Fill, SizeMode = SvgImageSizeMode.Zoom, TabStop = false };
    private readonly PictureBox _picture = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, TabStop = false };

    internal BrandMark(int size, Color vectorColor)
    {
        Size = new Size(size, size);
        Padding = new Padding(4);
        AccessibleName = "Mağaza logosu";
        TabStop = false;
        _vector.SvgImage = CrimsonIcons.Image("brand", vectorColor);
        Controls.AddRange([_vector, _picture]);
        Reload();
    }

    internal void Reload()
    {
        var previous = _picture.Image;
        _picture.Image = DesktopAppearance.Current.OpenLogo();
        previous?.Dispose();
        _picture.Visible = _picture.Image is not null;
        _vector.Visible = _picture.Image is null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            var image = _picture.Image;
            _picture.Image = null;
            image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
