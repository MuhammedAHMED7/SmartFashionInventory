using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Identity;

internal static class StaffEndpoints
{
    public static void MapStaffIdentity(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1");
        var auth = api.MapGroup("/auth");
        auth.MapGet("/registration-options", (StaffIdentity staff, CancellationToken ct) => staff.OptionsAsync(ct))
            .AllowAnonymous().RequireRateLimiting("staff-options");
        auth.MapPost("/registrations", async (RegisterEmployee input, StaffIdentity staff, CancellationToken ct) =>
        {
            await staff.RegisterAsync(input, ct);
            return Results.Accepted();
        }).AllowAnonymous().RequireRateLimiting("staff-registration");
        auth.MapPost("/personnel/login", (StaffLogin input, StaffIdentity staff, CancellationToken ct) =>
            staff.LoginAsync(input, management: false, ct)).AllowAnonymous().RequireRateLimiting("staff-login");
        auth.MapPost("/management/login", (StaffLogin input, StaffIdentity staff, CancellationToken ct) =>
            staff.LoginAsync(input, management: true, ct)).AllowAnonymous().RequireRateLimiting("staff-login");
        auth.MapPost("/refresh", (RefreshStaffSession input, StaffIdentity staff, CancellationToken ct) =>
            staff.RefreshAsync(input, ct)).AllowAnonymous().RequireRateLimiting("staff-refresh");

        auth.MapPost("/logout", async (HttpContext http, StaffIdentity staff, CancellationToken ct) =>
        {
            await staff.LogoutAsync(Hash(http), ct);
            return Results.NoContent();
        }).RequireAuthorization();
        auth.MapPost("/password", async (ChangeStaffPassword request, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
        {
            await staff.ChangePasswordAsync(Hash(http), request, ct);
            return Results.NoContent();
        }).RequireAuthorization().RequireRateLimiting("staff-sensitive");
        api.MapGet("/me", (HttpContext http, StaffIdentity staff, CancellationToken ct) => staff.ProfileAsync(Hash(http), ct))
            .RequireAuthorization();
        api.MapGet("/me/locations", (HttpContext http, StaffIdentity staff, CancellationToken ct) => staff.LocationsAsync(Hash(http), ct))
            .RequireAuthorization();

        var admin = api.MapGroup("/staff").RequireAuthorization();
        admin.MapGet("/approvals", ([AsParameters] ApprovalFilter query, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
            staff.ApprovalsAsync(Hash(http), query, ct));
        admin.MapGet("/requests", (int? offset, HttpContext http, StaffIdentity staff, CancellationToken ct) => staff.RequestsAsync(Hash(http), offset ?? 0, ct));
        admin.MapGet("/requests/{id:int}", (int id, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
            staff.RequestAsync(Hash(http), id, ct));
        admin.MapPost("/requests/{id:int}/recommendation", async (int id, RecommendAccount input, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
        {
            await staff.RecommendAsync(Hash(http), id, input, ct);
            return Results.NoContent();
        });
        admin.MapPost("/requests/{id:int}/decision", async (int id, DecideAccount input, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
        {
            await staff.DecideAsync(Hash(http), id, input, ct);
            return Results.NoContent();
        });
        admin.MapGet("/employees", (int? locationId, int? roleId, int? offset, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
            staff.EmployeesAsync(Hash(http), locationId, roleId, offset ?? 0, ct));
        admin.MapPut("/employees/{id:int}/assignment", async (int id, AssignEmployee input, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
        {
            await staff.AssignAsync(Hash(http), id, input, ct);
            return Results.NoContent();
        });
        admin.MapPut("/employees/{id:int}/suspension", async (int id, SetEmployeeSuspension input, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
        {
            await staff.SuspendAsync(Hash(http), id, input, ct);
            return Results.NoContent();
        });
        admin.MapGet("/delegations", (int? offset, HttpContext http, StaffIdentity staff, CancellationToken ct) => staff.DelegationsAsync(Hash(http), offset ?? 0, ct));
        admin.MapPost("/delegations", async (GrantDelegation input, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
        {
            await staff.GrantAsync(Hash(http), input, ct);
            return Results.NoContent();
        });
        admin.MapPost("/delegations/{id:int}/revocation", async (int id, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
        {
            await staff.RevokeAsync(Hash(http), id, ct);
            return Results.NoContent();
        });
        admin.MapGet("/history", (int? locationId, int? offset, HttpContext http, StaffIdentity staff, CancellationToken ct) => staff.HistoryAsync(Hash(http), locationId, offset ?? 0, ct));
        admin.MapPost("/authority/transfer", (StartManagerTransfer input, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
            staff.StartTransferAsync(Hash(http), input, ct)).RequireRateLimiting("staff-sensitive");
        admin.MapPost("/authority/acceptance", (AcceptManagerTransfer input, HttpContext http, StaffIdentity staff, CancellationToken ct) =>
            staff.AcceptTransferAsync(Hash(http), input, ct)).RequireRateLimiting("staff-sensitive");
    }

    internal static string Hash(HttpContext http) =>
        http.User.FindFirst(StaffAuthenticationHandler.AccessClaim)?.Value ?? throw StaffFailure.Unauthenticated();
}
