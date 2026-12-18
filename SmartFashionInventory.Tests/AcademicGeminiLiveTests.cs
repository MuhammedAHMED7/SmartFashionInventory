using System.Net.Http;
using System.Text.Json;
using SmartFashionInventory.Api.Assistant;
using SmartFashionInventory.Api.Identity;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [AcademicGeminiLiveFact]
    [Trait("Area", "AcademicLive")]
    public async Task AcademicGeminiReturnsValidatedSizingChoicesFromActualProvider()
    {
        var key = Environment.GetEnvironmentVariable("Gemini__ApiKey");
        using var diagnostic = new ProviderDiagnosticHandler(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        using var http = new HttpClient(diagnostic, disposeHandler: false)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/"),
            Timeout = Timeout.InfiniteTimeSpan
        };
        var provider = new GeminiClient(http, new FixedOptions(new GeminiOptions
        {
            ApiKey = key, TimeoutSeconds = 20
        }));
        var measurements = new FitInput("top", "Regular", "M", "170–179", "60–74", null, null, null);
        ProviderVariant[] variants = [new("v1", "M", "c1"), new("v2", "L", "c2")];
        ProviderChoice[] choices;
        try { choices = await provider.RankAsync(measurements, variants, default); }
        catch (StaffFailure failure)
        {
            Assert.Fail($"Gerçek Gemini denemesi başarısız: {failure.Code}; {diagnostic.Result}");
            return;
        }
        Assert.NotEmpty(choices);
        Assert.All(choices, choice => Assert.Contains(variants, variant =>
            variant.Variant == choice.Variant && variant.Size == choice.Size && variant.Color == choice.Color));
    }

    private sealed class ProviderDiagnosticHandler(HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler)
    {
        public string Result { get; private set; } = "HTTP yanıtı yok";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            Result = $"HTTP {(int)response.StatusCode}";
            if (response.StatusCode is not (System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden) ||
                response.Content.Headers.ContentLength > 8192)
                return response;

            // Do not print provider response bodies, which may contain credential-related details.
            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var buffer = new byte[8192];
            var bytesRead = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, cancellationToken);
            var body = System.Text.Encoding.UTF8.GetString(buffer, 0, bytesRead);
            if (body.Contains("not allowed by policy", StringComparison.OrdinalIgnoreCase))
                Result += "; istek işlem politikası tarafından engellendi";
            else
            {
                try
                {
                    using var document = JsonDocument.Parse(body);
                    if (document.RootElement.TryGetProperty("error", out var error) &&
                        error.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var detail in details.EnumerateArray())
                        {
                            if (detail.TryGetProperty("reason", out var reason) && reason.ValueKind == JsonValueKind.String &&
                                reason.GetString() is "ACCESS_DENIED" or "API_KEY_INVALID" or "API_KEY_EXPIRED" or
                                    "API_KEY_SERVICE_BLOCKED" or "ACCESS_TOKEN_TYPE_UNSUPPORTED" or "SERVICE_DISABLED")
                                Result += $"; {reason.GetString()}";
                        }
                    }
                }
                catch (JsonException) { }
            }
            return response;
        }
    }

    private sealed class AcademicGeminiLiveFactAttribute : FactAttribute
    {
        public AcademicGeminiLiveFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SFI_ACADEMIC_GEMINI_FREE_APPROVED") != "1" ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Gemini__ApiKey")))
                Skip = "A user-confirmed free-tier project and a private server key are required.";
        }
    }
}
