using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Identity;

internal sealed partial class StaffIdentity
{
    public Task<StaffRequest[]> RequestsAsync(string hash, int offset, CancellationToken stop) =>
        ReadRequestsAsync(hash, null, offset, stop);

    public async Task<StaffRequest> RequestAsync(string hash, int id, CancellationToken stop) =>
        (await ReadRequestsAsync(hash, id, 0, stop)).SingleOrDefault() ?? throw StaffFailure.Missing();

    private async Task<StaffRequest[]> ReadRequestsAsync(string hash, int? id, int offset, CancellationToken stop)
    {
        var (_, actor) = await RequireSessionAsync(hash, stop);
        var scope = actor.Scope(StaffPermissions.Review);
        var requests = await (from request in _db.Set<EmployeeRequest>().AsNoTracking()
                              join applicant in _db.Set<User>() on request.ApplicantUserId equals applicant.Id
                              where (id == null || request.Id == id) &&
                                (actor.IsOwner || (request.RequestedLocationId != null && scope.Contains(request.RequestedLocationId.Value)))
                              orderby request.Status, request.RequestedAt descending, request.Id descending
                              select new { request, applicant.DisplayName, applicant.Username, applicant.WorkEmail }).Skip(Math.Max(0, offset)).Take(100).ToListAsync(stop);

        var ids = requests.Select(row => row.request.Id).ToArray();
        var reviews = await (from review in _db.Set<AccountReview>().AsNoTracking()
                             join reviewer in _db.Set<User>() on review.ReviewerId equals reviewer.Id
                             where ids.Contains(review.RequestId)
                             orderby review.SubmittedAt
                             select new { review.RequestId, Value = new RequestReview(review.ReviewerId,
                                 reviewer.DisplayName, review.Approve, review.Reason, review.SubmittedAt) }).ToListAsync(stop);
        var byRequest = reviews.ToLookup(row => row.RequestId, row => row.Value);
        var locations = actor.Profile.Locations.ToDictionary(location => location.Id);
        return requests.Select(row => new StaffRequest(row.request.Id, row.request.ApplicantUserId, row.DisplayName,
            row.Username, row.WorkEmail, StaffRules.Role(row.request.RequestedRoleId),
            row.request.RequestedLocationId is int location ? locations.GetValueOrDefault(location) : null,
            (int)row.request.Status, byRequest[row.request.Id].ToArray())).ToArray();
    }

    public async Task RecommendAsync(string hash, int requestId, RecommendAccount input, CancellationToken stop) =>
        await WriteAsync(async () =>
        {
            var (_, actor) = await RequireSessionAsync(hash, stop);
            var request = await _db.Set<EmployeeRequest>().FindAsync([requestId], stop) ?? throw StaffFailure.Missing();
            actor.Demand(StaffPermissions.Recommend, request.RequestedLocationId);
            if (request.ApplicantUserId == actor.User.Id)
                throw StaffFailure.Denied();

            Pending(request);
            var reason = ValidReason(input.Reason, required: true)!;
            var review = await _db.Set<AccountReview>().FindAsync([requestId, actor.User.Id], stop);
            if (review is null)
            {
                review = new AccountReview { RequestId = requestId, ReviewerId = actor.User.Id };
                _db.Add(review);
            }

            review.Approve = input.Approve;
            review.Reason = reason;
            review.SubmittedAt = Now;
            Audit(input.Approve ? "request-approval-recommended" : "request-rejection-recommended",
                actor.User.Id, request.ApplicantUserId, request.RequestedLocationId);
            return true;
        }, stop);

    public async Task DecideAsync(string hash, int requestId, DecideAccount input, CancellationToken stop) =>
        await WriteAsync(async () =>
        {
            var (_, actor) = await RequireSessionAsync(hash, stop);
            actor.DemandOwner();
            var request = await _db.Set<EmployeeRequest>().FindAsync([requestId], stop) ?? throw StaffFailure.Missing();
            Pending(request);
            var employee = await _db.Set<User>().FindAsync([request.ApplicantUserId], stop) ?? throw StaffFailure.Missing();
            if (employee.Status != AccountStatus.Pending)
                throw StaffFailure.Conflict("Hesap artık onay beklemiyor.");

            var reason = ValidReason(input.Reason, required: !input.Approve);
            if (input.Approve)
            {
                if (input.RoleId is not int role || !StaffRules.IsEmployeeRole(role))
                    throw StaffFailure.Invalid("Yalnızca bir personel görevi atayabilirsiniz.");

                var locations = await RequireLocationsAsync(role, input.LocationIds, stop);
                employee.AssignRole(role);
                await ReplaceLocationsAsync(employee.Id, locations, stop);
                employee.SetStatus(AccountStatus.Active);
            }
            else
            {
                employee.SetStatus(AccountStatus.Rejected);
            }

            request.Decide(actor.User.Id, input.Approve, reason, Now);
            Audit(input.Approve ? "request-approved" : "request-rejected", actor.User.Id, employee.Id, request.RequestedLocationId);
            return true;
        }, stop);

    public async Task<EmployeeRow[]> EmployeesAsync(string hash, int? locationId, int? roleId, int offset, CancellationToken stop)
    {
        var (_, actor) = await RequireSessionAsync(hash, stop);
        var scope = actor.Scope(StaffPermissions.Employees);
        if (locationId is int filter)
        {
            actor.Demand(StaffPermissions.Employees, filter);
            scope = [filter];
        }

        var all = actor.IsOwner && locationId is null;
        var rows = await _db.Set<User>().AsNoTracking().Where(user => (!roleId.HasValue || user.RoleId == roleId) &&
                (all || _db.Set<UserLocationAssignment>().Any(a => a.UserId == user.Id && scope.Contains(a.LocationId))))
            .OrderBy(user => user.DisplayName).ThenBy(user => user.Id).Skip(Math.Max(0, offset)).Take(100)
            .Select(user => new { user.Id, user.DisplayName, user.Username, user.WorkEmail, user.Status, user.RoleId })
            .ToListAsync(stop);
        var ids = rows.Select(row => row.Id).ToArray();
        var assigned = await (from entry in _db.Set<UserLocationAssignment>()
                              join location in _db.Set<InventoryLocation>() on entry.LocationId equals location.Id
                              where ids.Contains(entry.UserId) && (all || scope.Contains(entry.LocationId))
                              orderby location.Name
                              select new { entry.UserId, Location = new WorkLocation(location.Id, location.Name, (int)location.Kind) }).ToListAsync(stop);
        var byEmployee = assigned.ToLookup(row => row.UserId, row => row.Location);
        return rows.Select(row => new EmployeeRow(row.Id, row.DisplayName, row.Username, row.WorkEmail, (int)row.Status,
            row.RoleId, row.RoleId is int role ? StaffRules.Role(role).Name : null, byEmployee[row.Id].ToArray())).ToArray();
    }

    public async Task AssignAsync(string hash, int userId, AssignEmployee input, CancellationToken stop) =>
        await WriteAsync(async () =>
        {
            var (_, actor) = await RequireSessionAsync(hash, stop);
            actor.DemandOwner();
            var employee = await RequireManagedEmployeeAsync(actor, userId, stop);
            if (!StaffRules.IsEmployeeRole(input.RoleId))
                throw StaffFailure.Denied();

            var locations = await RequireLocationsAsync(input.RoleId, input.LocationIds, stop);
            await ReplaceLocationsAsync(employee.Id, locations, stop);
            employee.AssignRole(input.RoleId);
            await RevokeDelegationsAsync(employee.Id, stop);
            await RevokeSessionsAsync(employee.Id, stop);
            foreach (var locationId in locations)
                Audit("employee-assigned", actor.User.Id, employee.Id, locationId);

            return true;
        }, stop);

    public async Task SuspendAsync(string hash, int userId, SetEmployeeSuspension input, CancellationToken stop) =>
        await WriteAsync(async () =>
        {
            var (_, actor) = await RequireSessionAsync(hash, stop);
            actor.DemandOwner();
            var employee = await RequireManagedEmployeeAsync(actor, userId, stop);
            var status = input.Suspended ? AccountStatus.Suspended : AccountStatus.Active;
            if (employee.Status == status)
                return true;

            var sites = await _db.Set<UserLocationAssignment>().Where(a => a.UserId == userId)
                .Select(a => a.LocationId).ToArrayAsync(stop);
            if (!input.Suspended && sites.Length == 0)
                throw StaffFailure.Conflict("Hesabı etkinleştirmeden önce çalışma konumu atayın.");

            employee.SetStatus(status);
            await RevokeSessionsAsync(employee.Id, stop);
            if (input.Suspended)
                await RevokeDelegationsAsync(employee.Id, stop);

            foreach (var site in sites)
                Audit(input.Suspended ? "employee-suspended" : "employee-reactivated", actor.User.Id, employee.Id, site);

            return true;
        }, stop);

    public async Task<WorkLocation[]> LocationsAsync(string hash, CancellationToken stop) =>
        (await RequireSessionAsync(hash, stop)).Actor.Profile.Locations;

    public async Task<IdentityAuditRow[]> HistoryAsync(string hash, int? locationId, int offset, CancellationToken stop)
    {
        var (_, actor) = await RequireSessionAsync(hash, stop);
        var scope = actor.Scope(StaffPermissions.History);
        if (locationId is int filter)
        {
            actor.Demand(StaffPermissions.History, filter);
            scope = [filter];
        }

        var all = actor.IsOwner && locationId is null;
        return await _db.AuditLogs.AsNoTracking()
            .Where(entry => entry.Reference.StartsWith("identity:") &&
                (all || (entry.LocationId != null && scope.Contains(entry.LocationId.Value))))
            .OrderByDescending(entry => entry.OccurredAt).ThenByDescending(entry => entry.Id).Skip(Math.Max(0, offset)).Take(100)
            .Select(entry => new IdentityAuditRow(entry.OccurredAt, entry.Action, entry.ActorUserId, entry.LocationId, entry.Reference))
            .ToArrayAsync(stop);
    }

    public async Task<DelegationRow[]> DelegationsAsync(string hash, int offset, CancellationToken stop)
    {
        var (_, actor) = await RequireSessionAsync(hash, stop);
        actor.DemandOwner();
        return await (from grant in _db.Set<UserPermission>().AsNoTracking()
                      join permission in _db.Set<Permission>() on grant.PermissionId equals permission.Id
                      where grant.LocationId != null && grant.ExpiresAt != null
                      orderby grant.GrantedAt descending, grant.Id descending
                      select new DelegationRow(grant.Id, grant.UserId, permission.Code, grant.LocationId!.Value,
                          grant.GrantedAt, grant.ExpiresAt!.Value, grant.RevokedAt)).Skip(Math.Max(0, offset)).Take(100).ToArrayAsync(stop);
    }

    public async Task GrantAsync(string hash, GrantDelegation input, CancellationToken stop) =>
        await WriteAsync(async () =>
        {
            var (_, actor) = await RequireSessionAsync(hash, stop);
            actor.DemandOwner();
            if (actor.User.Id == input.UserId || !StaffRules.Delegable.Contains(input.Permission, StringComparer.Ordinal))
                throw StaffFailure.Denied();

            var employee = await _db.Set<User>().FindAsync([input.UserId], stop) ?? throw StaffFailure.Missing();
            if (employee.RoleId != StaffRules.Assistant || employee.Status != AccountStatus.Active ||
                !await _db.Set<UserLocationAssignment>().AnyAsync(a => a.UserId == input.UserId && a.LocationId == input.LocationId, stop))
                throw StaffFailure.Denied();

            var now = Now;
            if (input.ExpiresAt <= now || input.ExpiresAt > now.AddDays(30))
                throw StaffFailure.Invalid("Yetki bitişi gelecekte ve en fazla 30 gün içinde olmalıdır.");

            var permission = await _db.Set<Permission>()
                .SingleOrDefaultAsync(p => p.Code == input.Permission && !p.OwnerOnly && p.Delegable, stop)
                ?? throw StaffFailure.Denied();
            var existing = await _db.Set<UserPermission>().SingleOrDefaultAsync(p => p.UserId == input.UserId &&
                p.LocationId == input.LocationId && p.PermissionId == permission.Id && p.RevokedAt == null, stop);
            if (existing is not null)
            {
                if (existing.ExpiresAt is null || existing.ExpiresAt > now)
                    throw StaffFailure.Conflict("Bu konumda bu yetki zaten verilmiş.");

                existing.Revoke(now);
                await _db.SaveChangesAsync(stop);
            }

            _db.Add(new UserPermission
            {
                UserId = employee.Id, PermissionId = permission.Id, LocationId = input.LocationId,
                GrantedByUserId = actor.User.Id, GrantedAt = now, ExpiresAt = input.ExpiresAt.ToUniversalTime()
            });
            Audit("delegation-granted", actor.User.Id, employee.Id, input.LocationId);
            return true;
        }, stop);

    public async Task RevokeAsync(string hash, int delegationId, CancellationToken stop) =>
        await WriteAsync(async () =>
        {
            var (_, actor) = await RequireSessionAsync(hash, stop);
            actor.DemandOwner();
            var grant = await _db.Set<UserPermission>().FindAsync([delegationId], stop) ?? throw StaffFailure.Missing();
            if (grant.RevokedAt is null)
            {
                grant.Revoke(Now);
                Audit("delegation-revoked", actor.User.Id, grant.UserId, grant.LocationId);
            }

            return true;
        }, stop);

    private async Task<User> RequireManagedEmployeeAsync(StaffActor actor, int userId, CancellationToken stop)
    {
        var employee = await _db.Set<User>().FindAsync([userId], stop) ?? throw StaffFailure.Missing();
        if (actor.User.Id == userId || employee.RoleId == StaffRules.Manager)
            throw StaffFailure.Denied();

        if (employee.Status is not (AccountStatus.Active or AccountStatus.Suspended))
            throw StaffFailure.Conflict("İşlem yalnızca onaylanmış hesaplar için yapılabilir.");

        return employee;
    }

    private async Task<int[]> RequireLocationsAsync(int role, int[]? input, CancellationToken stop)
    {
        if (input is not { Length: >= 1 and <= 50 } || input.Any(id => id <= 0))
            throw StaffFailure.Invalid("En az bir geçerli çalışma konumu seçin.");

        var locations = input.Distinct().ToArray();
        var found = await _db.Set<InventoryLocation>().Where(location => locations.Contains(location.Id))
            .Select(location => location.Kind).ToListAsync(stop);
        if (found.Count != locations.Length || found.Any(kind => !StaffRules.LocationAllowed(role, kind)))
            throw StaffFailure.Invalid("Seçilen görev bu çalışma konumunda kullanılamaz.");

        return locations;
    }

    private async Task ReplaceLocationsAsync(int userId, int[] locationIds, CancellationToken stop)
    {
        var existing = await _db.Set<UserLocationAssignment>().Where(a => a.UserId == userId).ToListAsync(stop);
        _db.RemoveRange(existing.Where(a => !locationIds.Contains(a.LocationId)));
        foreach (var id in locationIds.Except(existing.Select(a => a.LocationId)))
            _db.Add(new UserLocationAssignment { UserId = userId, LocationId = id });
    }

    private async Task RevokeDelegationsAsync(int id, CancellationToken stop)
    {
        var grants = await _db.Set<UserPermission>().Where(g => g.UserId == id && g.RevokedAt == null).ToListAsync(stop);
        foreach (var grant in grants)
            grant.Revoke(Now);
    }

    private static void Pending(EmployeeRequest request)
    {
        if (request.Status != EmployeeRequestStatus.Pending)
            throw StaffFailure.Conflict("Bu başvuru daha önce değerlendirildi.");
    }

    private static string? ValidReason(string? reason, bool required)
    {
        var trimmed = reason?.Trim();
        if (trimmed is { Length: > 500 } || (required && string.IsNullOrWhiteSpace(trimmed)))
            throw StaffFailure.Invalid("Gerekçeyi en fazla 500 karakterle yazın.");

        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
