using System.Net.Http;
using System.Net;
using System.Security.Cryptography;
using DevExpress.XtraEditors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartFashionInventory.Api.Assistant;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.SalesUi;
using SmartFashionInventory.Services;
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
            ApiKey = key, Model = Environment.GetEnvironmentVariable("Gemini__Model") ?? GeminiOptions.DefaultModel,
            TimeoutSeconds = 20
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

    [AcademicGeminiLiveFact]
    [Trait("Area", "AcademicLive")]
    public async Task AcademicGeminiReturnsAllowedRetailAdviceFromActualProvider()
    {
        using var diagnostic = new ProviderDiagnosticHandler(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        using var http = new HttpClient(diagnostic, disposeHandler: false)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/"), Timeout = Timeout.InfiniteTimeSpan
        };
        var provider = new GeminiClient(http, new FixedOptions(new GeminiOptions
        {
            ApiKey = Environment.GetEnvironmentVariable("Gemini__ApiKey"),
            Model = Environment.GetEnvironmentVariable("Gemini__Model") ?? GeminiOptions.DefaultModel, TimeoutSeconds = 20
        }));
        int[] advice;
        try { advice = await provider.SelectAdviceAsync("stock", "synthetic inventory signal", 2, default); }
        catch (StaffFailure failure)
        {
            Assert.Fail($"Gerçek Gemini perakende denemesi başarısız: {failure.Code}; {diagnostic.Result}");
            return;
        }
        Assert.NotEmpty(advice);
        Assert.All(advice, item => Assert.InRange(item, 1, 2));
        Assert.Equal(advice.Length, advice.Distinct().Count());
    }

    [AcademicGeminiDesktopFact]
    [Trait("Area", "AcademicLive")]
    public Task AcademicGeminiWorksThroughAuthorizedWinFormsAndPostgres() => RunAcademicLiveScenarioAsync(showDesktop: true);

    [AcademicGeminiApiFact]
    [Trait("Area", "AcademicLive")]
    public Task AcademicGeminiWorksThroughAuthorizedHttpsAndPostgres() => RunAcademicLiveScenarioAsync(showDesktop: false);

    private static async Task RunAcademicLiveScenarioAsync(bool showDesktop)
    {
        var scenario = showDesktop ? "ACADEMIC_LIVE_DESKTOP" : "ACADEMIC_LIVE";
        var ownerConnection = TestConnection(OwnerConnection, scenario, out var database);
        var runtimeConnection = TestConnection(RuntimeConnection, scenario, out var runtimeDatabase);
        Assert.Equal(database, runtimeDatabase);
        var config = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(config, ownerConnection);
        await using var db = new InventoryDbContext(config.Options);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.True(await DevelopmentDatabase.SeedAsync(db));
        await GrantFixturePermissionsAsync(db, runtimeConnection);
        var stockBefore = await db.Stocks.SumAsync(x => x.OnHand);

        // Use the actual API provider configured by the private process environment.
        await using var api = await TestApi.StartAsync("Development", runtimeConnection,
            settings: ["--AcademicLocalOnly=true", "--Notifications:WorkerEnabled=false"]);
        using var ownerHttp = api.CreateClient();
        using var live = await ownerHttp.GetAsync("/health/live");
        using var ready = await ownerHttp.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        using (var scope = api.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<StaffIdentity>()
                .BootstrapAsync("Akademik Deneme Yöneticisi", "Academic.Owner", password, password, default);
        var owner = new StaffApiClient(ownerHttp);
        await owner.SignInAsync(true, new StaffLogin("Academic.Owner", password));
        var shop = (await owner.RegistrationOptionsAsync()).Locations.First(x => x.Kind == 2);
        await owner.RegisterAsync(new RegisterEmployee("Akademik Deneme Satıcı", "Academic.Seller", null,
            4, shop.Id, password, password));
        var application = (await owner.GetAsync<StaffRequest[]>("/staff/requests")).Single(x => x.Username == "Academic.Seller");
        await owner.SendAsync(HttpMethod.Post, $"/staff/requests/{application.Id}/decision", new DecideAccount(true, 4, [shop.Id], null));

        using var sellerHttp = api.CreateClient();
        sellerHttp.Timeout = TimeSpan.FromSeconds(25);
        var seller = new StaffApiClient(sellerHttp);
        var profile = await seller.SignInAsync(false, new StaffLogin("Academic.Seller", password));
        var listing = (await seller.SizeGuideOptionsAsync(shop.Id, default)).First(x => x.ProductType == "Gömlek");
        // The seeded shop carries size S shirts. Match the synthetic fit to an available size.
        Assert.True(await db.Stocks.AnyAsync(x => x.LocationId == shop.Id && x.OnHand > x.Reserved &&
            x.Product.CategoryId == listing.CategoryId && x.Product.ProductType == listing.ProductType && x.Product.Size == "S"));
        if (!showDesktop)
        {
            var result = await seller.SizeGuideAsync(new SizeGuideRequest(shop.Id, listing.CategoryId, listing.ProductType,
                163, 53, 84, null, null, "S", SizeGuideFit.Regular, true), default);
            Assert.Equal(shop.Id, result.LocationId);
            Assert.True(result.Recommendation is not null, result.Explanation);
            Assert.Equal("S", result.Recommendation.Size);
            Assert.True(result.Recommendation.Available > 0);
            Assert.Equal(stockBefore, await db.Stocks.SumAsync(x => x.OnHand));
            await seller.SignOutAsync();
            await owner.SignOutAsync();
            return;
        }
        var appearance = Path.Combine(Path.GetTempPath(), $"sfi-academic-live-{Guid.NewGuid():N}");
        Console.WriteLine("Academic live: opening the actual WinForms guide.");
        await RunOnDesktopAsync(async () =>
        {
            Console.WriteLine("Academic live: desktop dispatcher entered.");
            using var theme = DesktopAppearance.UseForTest(new DesktopAppearance(appearance));
            using var guide = new SizeGuideForm(seller, profile.Locations, shop.Id);
            guide.Show();
            Console.WriteLine("Academic live: WinForms guide shown.");
            await EventuallyAsync(() => Button(guide, "Beden Önerisi Al").Enabled, "Gerçek beden rehberi seçenekleri");
            Field<ComboBoxEdit>(guide, "Kategori").SelectedItem = listing.Category;
            Field<ComboBoxEdit>(guide, "Ürün Türü").SelectedItem = listing.ProductType;
            Field<SpinEdit>(guide, "Boy (cm)").Value = 163;
            Field<SpinEdit>(guide, "Kilo (kg)").Value = 53;
            Field<SpinEdit>(guide, "Göğüs (cm) · isteğe bağlı").Value = 84;
            Field<ComboBoxEdit>(guide, "Beden Tercihi").SelectedItem = "S";
            Field<CheckEdit>(guide, "Gemini gönderim onayı").Checked = true;
            Click(guide, "Beden Önerisi Al");
            Console.WriteLine("Academic live: one consented Gemini request submitted.");
            var deadline = DateTime.UtcNow.AddSeconds(25);
            while (!Button(guide, "Beden Önerisi Al").Enabled && DateTime.UtcNow < deadline)
                await Task.Delay(50);
            await EvidenceAsync(Environment.GetEnvironmentVariable("SFI_ACADEMIC_LIVE_EVIDENCE"), "real-gemini-size-guide", guide);
            Assert.Contains(Elements(guide), x => x.Text == "Stok ve fiyat doğrulandı.");
            guide.Close();
        }, TimeSpan.FromSeconds(90));
        Assert.Equal(stockBefore, await db.Stocks.SumAsync(x => x.OnHand));
        await seller.SignOutAsync();
        await owner.SignOutAsync();
    }

    private sealed class ProviderDiagnosticHandler(HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler)
    {
        public string Result { get; private set; } = "HTTP yanıtı yok";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            Result = $"HTTP {(int)response.StatusCode}";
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

    private sealed class AcademicGeminiDesktopFactAttribute : InteractiveWinFormsFactAttribute
    {
        public AcademicGeminiDesktopFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SFI_ACADEMIC_GEMINI_FREE_APPROVED") != "1" ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Gemini__ApiKey")) ||
                string.IsNullOrWhiteSpace(FixtureConnection(OwnerConnection, "ACADEMIC_LIVE_DESKTOP")) ||
                string.IsNullOrWhiteSpace(FixtureConnection(RuntimeConnection, "ACADEMIC_LIVE_DESKTOP")))
                Skip = "A verified free-tier key and an isolated PostgreSQL WinForms fixture are required.";
        }
    }

    private sealed class AcademicGeminiApiFactAttribute : FactAttribute
    {
        public AcademicGeminiApiFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SFI_ACADEMIC_GEMINI_FREE_APPROVED") != "1" ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Gemini__ApiKey")) ||
                string.IsNullOrWhiteSpace(FixtureConnection(OwnerConnection, "ACADEMIC_LIVE")) ||
                string.IsNullOrWhiteSpace(FixtureConnection(RuntimeConnection, "ACADEMIC_LIVE")))
                Skip = "A verified free-tier key and an isolated PostgreSQL API fixture are required.";
        }
    }
}
