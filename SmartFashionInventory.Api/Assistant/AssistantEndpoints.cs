using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Assistant;

internal static class AssistantEndpoints
{
    internal static void MapAssistant(this WebApplication app)
    {
        var routes = app.MapGroup("/api/v1/assistant").RequireAuthorization();
        routes.MapGet("/capabilities", (HttpContext ctx, SizeGuideService service, CancellationToken stop) =>
            service.CapabilitiesAsync(StaffEndpoints.Hash(ctx), stop)).RequireRateLimiting("assistant-read");
        routes.MapGet("/retail/options", (HttpContext ctx, RetailAssistant assistant, CancellationToken stop) =>
            assistant.OptionsAsync(StaffEndpoints.Hash(ctx), stop)).RequireRateLimiting("assistant-read");
        routes.MapPost("/retail/report", (RetailQuestion input, HttpContext ctx, RetailAssistant assistant, CancellationToken stop) =>
            assistant.AskAsync(StaffEndpoints.Hash(ctx), input, export: false, stop))
            .WithMetadata(new SizeGuideBody()).RequireRateLimiting("assistant-report");
        routes.MapPost("/retail/export", (RetailQuestion input, HttpContext ctx, RetailAssistant assistant, CancellationToken stop) =>
            assistant.AskAsync(StaffEndpoints.Hash(ctx), input, export: true, stop))
            .WithMetadata(new SizeGuideBody()).RequireRateLimiting("assistant-report");
        routes.MapGet("/size-guide/options", (int locationId, HttpContext ctx, SizeGuideService service, CancellationToken stop) =>
            service.FiltersAsync(StaffEndpoints.Hash(ctx), locationId, stop)).RequireRateLimiting("assistant-read");
        routes.MapPost("/size-guide", (SizeGuideRequest input, HttpContext ctx, SizeGuideService service, CancellationToken stop) =>
            service.RecommendAsync(StaffEndpoints.Hash(ctx), input, stop)).WithMetadata(new SizeGuideBody());
    }
}

internal sealed class SizeGuideBody;
