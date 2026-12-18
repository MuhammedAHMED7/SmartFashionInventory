using System.Net.Http;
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
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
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
            Assert.Fail($"Gerçek Gemini denemesi başarısız: {failure.Code}");
            return;
        }
        Assert.NotEmpty(choices);
        Assert.All(choices, choice => Assert.Contains(variants, variant =>
            variant.Variant == choice.Variant && variant.Size == choice.Size && variant.Color == choice.Color));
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
