using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Assistant;

internal sealed class AssistantRegistry
{
    internal static WorkLocation[] SizeGuideLocations(StaffActor actor)
    {
        if (!AssistantCapabilities.CanUseSizeGuide(actor.Profile)) return [];
        var sale = actor.Scope(SalesPermissions.Sell);
        var catalog = actor.Scope(InventoryPermissions.CatalogRead);
        var stock = actor.Scope(InventoryPermissions.InventoryRead);
        return actor.Profile.Locations.Where(x => x.Kind == (int)LocationKind.Department && sale.Contains(x.Id) &&
            catalog.Contains(x.Id) && stock.Contains(x.Id)).ToArray();
    }

    internal string[] Available(StaffActor actor) =>
        SizeGuideLocations(actor).Length == 0 ? [] : [AssistantCapabilities.SizeGuide];
}

internal sealed class GeminiBudget : IDisposable
{
    private readonly PartitionedRateLimiter<int> _employees;
    private readonly FixedWindowRateLimiter _store;
    private readonly ConcurrencyLimiter _inFlight = new(new ConcurrencyLimiterOptions { PermitLimit = 3, QueueLimit = 0 });

    public GeminiBudget(IOptions<GeminiOptions> settings)
    {
        var options = settings.Value;
        var employeeLimit = Math.Clamp(options.RequestsPerUserPerMinute, 1, 45);
        _employees = PartitionedRateLimiter.Create<int, int>(id => RateLimitPartition.GetFixedWindowLimiter(id, _ =>
            new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(1), PermitLimit = employeeLimit, QueueLimit = 0 }));
        _store = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = Math.Clamp(options.RequestsPerMinute, 1, 120),
            QueueLimit = 0
        });
    }

    internal RateLimitLease Begin(int employee)
    {
        var slot = _inFlight.AttemptAcquire();
        if (!slot.IsAcquired)
        {
            slot.Dispose();
            throw Limit();
        }

        using var user = _employees.AttemptAcquire(employee);
        if (user.IsAcquired)
        {
            using var total = _store.AttemptAcquire();
            if (total.IsAcquired) return slot;
        }

        slot.Dispose();
        throw Limit();
    }

    private static StaffFailure Limit() => new(429, "ai_rate_limit", "Yapay zekâ istek sınırına ulaşıldı. Biraz bekleyip yeniden deneyin.");

    public void Dispose()
    {
        _employees.Dispose();
        _store.Dispose();
        _inFlight.Dispose();
    }
}

internal sealed class SizeGuideService(StaffIdentity identity, AssistantRegistry registry, SizeGuideCatalog catalog,
    IGeminiClient gemini, GeminiBudget budget, IOptionsMonitor<GeminiOptions> settings)
{
    internal async Task<string[]> CapabilitiesAsync(string hash, CancellationToken stop) =>
        registry.Available(await identity.InventoryActorAsync(hash, stop));

    internal async Task<SizeGuideFilter[]> FiltersAsync(string hash, int site, CancellationToken stop)
    {
        await AuthorizeAsync(hash, site, stop);
        return await catalog.FiltersAsync(site, stop);
    }

    internal async Task<SizeGuideResponse> RecommendAsync(string hash, SizeGuideRequest request, CancellationToken stop)
    {
        var actor = await AuthorizeAsync(hash, request.LocationId, stop);
        SizeGuideInput.Validate(request);
        var charts = settings.CurrentValue.SizeCharts;
        var matchingSkus = charts.Where(chart => chart.Value is not null && chart.Value.Matches(request))
            .Take(256).Select(chart => chart.Key.Trim().ToUpperInvariant()).ToArray();
        if (matchingSkus.Length > 0)
        {
            var charted = await catalog.WithChartsAsync(request, matchingSkus, stop);
            if (charted.Length > 0)
            {
                var preferred = SizeGuideInput.SizeToken(request.PreferredSize);
                var matches = charted.OrderByDescending(p => preferred is not null && SizeGuideInput.SizeToken(p.Size) == preferred)
                    .ThenByDescending(p => p.Available).ThenBy(p => p.ProductId).Take(3).ToArray();
                await AuthorizeAsync(hash, request.LocationId, stop);
                return new(request.LocationId, request.Fit, matches[0], matches[1..],
                    "Girilen ölçüler mağazanın SKU ölçü tablosundaki aralıklara uyuyor. Kalıp tercihini ürünü deneyerek doğrulayın.", "chart");
            }
        }
        var variants = await catalog.ShortlistAsync(request, stop);
        if (variants.Length == 0) return Empty(request, "Seçilen reyonda bu ürün türü için uygun stok bulunamadı.");

        var colorCodes = variants.Select(x => x.Product.Color).Distinct(StringComparer.Ordinal)
            .Select((color, index) => (color, code: $"c{index + 1}")).ToDictionary(x => x.color, x => x.code, StringComparer.Ordinal);
        var aliases = variants.Select((variant, index) => new ProviderVariant($"v{index + 1}", variant.SizeToken,
            colorCodes[variant.Product.Color])).ToArray();
        var eligible = aliases.Select((alias, index) => (alias, variant: variants[index]))
            .ToDictionary(x => x.alias.Variant, StringComparer.Ordinal);

        ProviderChoice[] ranked;
        using (budget.Begin(actor.User.Id))
            ranked = await gemini.RankAsync(SizeGuideInput.ToProvider(request), aliases, stop);
        // The request may have waited while stock, the catalog, or the employee's session changed.
        await AuthorizeAsync(hash, request.LocationId, stop);
        if (ranked.Length == 0) return Empty(request, "Gemini uygun bir beden öneremedi. Farklı bir beden tercihi deneyin.");

        var picks = (from choice in ranked
                     where eligible.TryGetValue(choice.Variant, out var item) && item.alias.Size == choice.Size &&
                           item.alias.Color == choice.Color
                     select (choice.Reason, Candidate: eligible[choice.Variant].variant)).ToArray();
        if (picks.Length == 0) throw GeminiClient.InvalidReply();

        var current = (await catalog.CurrentAsync(request, picks.Select(x => x.Candidate.Product.ProductId).ToArray(), stop))
            .ToDictionary(x => x.Product.ProductId);
        var verified = (from pick in picks
                        where current.TryGetValue(pick.Candidate.Product.ProductId, out var fresh) &&
                              fresh.Product.Sku == pick.Candidate.Product.Sku && fresh.Product.Size == pick.Candidate.Product.Size &&
                              fresh.Product.Color == pick.Candidate.Product.Color
                        select (pick.Reason, current[pick.Candidate.Product.ProductId].Product)).ToArray();
        if (verified.Length == 0)
            return Empty(request, "Önerilen bedenlerin stok durumu değişti. Güncel stok için yeniden deneyin.");

        var first = verified[0];
        return new SizeGuideResponse(request.LocationId, request.Fit, first.Product,
            verified.Skip(1).Select(x => x.Product).ToArray(), first.Reason switch
            {
                "roomier" => "Gönderilen ölçü aralıkları ve kalıp tercihiyle daha rahat bir seçenek.",
                "slimmer" => "Gönderilen ölçü aralıkları ve kalıp tercihiyle daha yakın oturan bir seçenek.",
                _ => "Gönderilen ölçü aralıklarına ve kalıp tercihine en yakın stok seçeneği."
            });
    }

    private async Task<StaffActor> AuthorizeAsync(string hash, int site, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        if (!AssistantRegistry.SizeGuideLocations(actor).Any(x => x.Id == site)) throw StaffFailure.Denied();
        return actor;
    }

    private static SizeGuideResponse Empty(SizeGuideRequest request, string explanation) =>
        new(request.LocationId, request.Fit, null, [], explanation);
}
