using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SmartFashionInventory.Data;

namespace SmartFashionInventory.Services;

public sealed class GeminiGuideService : IGeminiGuideService
{
    private const string DefaultModel = "gemini-2.5-flash";
    private const string GeminiEndpoint = "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent";
    private static readonly HttpClient HttpClient = CreateHttpClient();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _dbContext;
    private readonly IConfiguration _configuration;

    public GeminiGuideService(AppDbContext dbContext, IConfiguration? configuration = null)
    {
        _dbContext = dbContext;
        _configuration = configuration ?? BuildConfiguration();
    }

    public async Task<GeminiGuideResult> GetGuideAsync(
        GeminiGuideRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationResult = ValidateRequest(request);
        if (validationResult is not null)
        {
            return GeminiGuideResult.Failure(validationResult);
        }

        var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY")
            ?? _configuration["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return GeminiGuideResult.Failure(
                "Gemini API anahtarı bulunamadı. Gemini:ApiKey ayarını veya GEMINI_API_KEY ortam değişkenini tanımlayın.");
        }

        try
        {
            var products = await LoadAvailableProductsAsync(request.HedefKategori, cancellationToken);
            var prompt = BuildPrompt(request, products);
            var model = _configuration["Gemini:Model"] ?? DefaultModel;
            var endpoint = string.Format(GeminiEndpoint, Uri.EscapeDataString(model));

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
            httpRequest.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey.Trim());
            httpRequest.Content = new StringContent(
                JsonSerializer.Serialize(new GeminiRequestBody
                {
                    Contents =
                    [
                        new GeminiContent
                        {
                            Parts =
                            [
                                new GeminiPart { Text = prompt }
                            ]
                        }
                    ],
                    GenerationConfig = new GeminiGenerationConfig
                    {
                        Temperature = 0.2,
                        MaxOutputTokens = 900
                    }
                }, JsonOptions),
                Encoding.UTF8,
                "application/json");

            using var response = await HttpClient.SendAsync(httpRequest, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return GeminiGuideResult.Failure(
                    $"Gemini servisi yanıt vermedi ({(int)response.StatusCode} {response.StatusCode}). {GetApiErrorMessage(responseBody)}");
            }

            var generatedText = ExtractGeneratedText(responseBody);
            return string.IsNullOrWhiteSpace(generatedText)
                ? GeminiGuideResult.Failure("Gemini yanıtında kullanılabilir bir öneri bulunamadı.")
                : GeminiGuideResult.Succeeded(generatedText.Trim());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return GeminiGuideResult.Failure("Gemini öneri isteği iptal edildi.");
        }
        catch (HttpRequestException ex)
        {
            return GeminiGuideResult.Failure($"Gemini servisine bağlanılamadı: {ex.Message}");
        }
        catch (JsonException)
        {
            return GeminiGuideResult.Failure("Gemini servisinden beklenmeyen bir yanıt alındı.");
        }
        catch (Exception ex)
        {
            return GeminiGuideResult.Failure($"Yapay zeka rehberi çalışırken hata oluştu: {ex.Message}");
        }
    }

    private async Task<List<GuideProduct>> LoadAvailableProductsAsync(
        string hedefKategori,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .Where(product => product.StokAdedi > 0);

        if (!string.Equals(hedefKategori, "Tümü", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(product => product.Category.Ad == hedefKategori);
        }

        return await query
            .OrderBy(product => product.Category.Ad)
            .ThenBy(product => product.Ad)
            .Select(product => new GuideProduct(
                product.Ad,
                product.Category.Ad,
                product.Beden,
                product.Renk,
                product.SatisFiyati,
                product.StokAdedi))
            .ToListAsync(cancellationToken);
    }

    private static string BuildPrompt(GeminiGuideRequest request, IReadOnlyList<GuideProduct> products)
    {
        var productSummary = products.Count == 0
            ? "Seçilen kategoride stokta ürün bulunmuyor."
            : string.Join(
                Environment.NewLine,
                products.Select(product =>
                    $"- Ürün: {product.Ad} | Kategori: {product.Kategori} | Beden: {product.Beden} | Renk: {product.Renk} | Fiyat: {product.SatisFiyati:C2} | Stok: {product.StokAdedi}"));

        return $"""
            Sen bir giyim mağazasında satıcıya yardımcı olan Türkçe bir ürün ve beden rehberisin.
            Aşağıdaki müşteriye göre yaklaşık beden ve stok önerisi hazırla.

            Müşteri boyu: {request.BoyCm:0.##} cm
            Müşteri kilosu: {request.KiloKg:0.##} kg
            Hedef kategori: {request.HedefKategori}
            Kalıp / tercih notu: {request.TercihNotu ?? "Belirtilmedi"}

            Stokta bulunan ürünler:
            {productSummary}

            Yanıtını Türkçe ve aşağıdaki başlıklarla ver:
            1. Tahmini uygun beden: S/M/L/XL veya çocuk yaş/beden aralığı. Bunun yaklaşık bir öneri olduğunu belirt.
            2. Stokta bulunan en uygun ürünler: Yalnızca yukarıdaki listede bulunan ve stok adedi 0'dan büyük ürünleri öner; ürün adı, beden, renk, fiyat ve stok adedini yaz.
            3. Satıcının müşteriye söyleyebileceği kısa öneri metni.
            Ölçü garantisi verme; müşterinin ürün ölçü tablosunu kontrol etmesini ve mümkünse denemesini öner.
            """;
    }

    private static string? ValidateRequest(GeminiGuideRequest request)
    {
        if (request.BoyCm is < 50 or > 250)
        {
            return "Boy 50 ile 250 cm arasında olmalıdır.";
        }

        if (request.KiloKg is < 2 or > 300)
        {
            return "Kilo 2 ile 300 kg arasında olmalıdır.";
        }

        var validCategories = new[] { "Tümü", "Erkek", "Bayan", "Çocuk" };
        if (!validCategories.Contains(request.HedefKategori, StringComparer.OrdinalIgnoreCase))
        {
            return "Geçerli bir hedef kategori seçin.";
        }

        if (request.TercihNotu?.Length > 300)
        {
            return "Tercih notu 300 karakterden uzun olamaz.";
        }

        return null;
    }

    private static string ExtractGeneratedText(string responseBody)
    {
        using var document = JsonDocument.Parse(responseBody);
        var textParts = document.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")
            .EnumerateArray()
            .Select(part => part.TryGetProperty("text", out var text) ? text.GetString() : null)
            .Where(text => !string.IsNullOrWhiteSpace(text));

        return string.Join(Environment.NewLine, textParts);
    }

    private static string GetApiErrorMessage(string responseBody)
    {
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (document.RootElement.TryGetProperty("error", out var error) &&
                error.TryGetProperty("message", out var message))
            {
                return message.GetString() ?? string.Empty;
            }
        }
        catch (JsonException)
        {
            // The HTTP status is already shown to the user.
        }

        return "Ayrıntılı hata bilgisi alınamadı.";
    }

    private static IConfiguration BuildConfiguration()
    {
        return new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: false)
            .Build();
    }

    private static HttpClient CreateHttpClient()
    {
        return new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(45)
        };
    }

    private sealed record GuideProduct(
        string Ad,
        string Kategori,
        string Beden,
        string Renk,
        decimal SatisFiyati,
        int StokAdedi);

    private sealed class GeminiRequestBody
    {
        public GeminiContent[] Contents { get; init; } = [];

        public GeminiGenerationConfig GenerationConfig { get; init; } = new();
    }

    private sealed class GeminiContent
    {
        public GeminiPart[] Parts { get; init; } = [];
    }

    private sealed class GeminiPart
    {
        public string Text { get; init; } = string.Empty;
    }

    private sealed class GeminiGenerationConfig
    {
        public double Temperature { get; init; }

        public int MaxOutputTokens { get; init; }
    }
}
