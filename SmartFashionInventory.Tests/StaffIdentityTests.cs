using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed class StaffIdentityTests
{
    private const string DatabaseVariable = "SFI_V3_AUTH_TEST_CONNECTION";
    private const string Prefix = "/api/v1";

    [StaffPostgresFact]
    public async Task IdentityAndRbacAreEnforcedThroughHttpsAndPostgres()
    {
        var requested = Environment.GetEnvironmentVariable(DatabaseVariable);
        if (!InventoryDatabaseOptions.TryValidate(requested, localOnly: true, out var connection, out var target)
            || !target!.StartsWith("sfi_v3_test_", StringComparison.Ordinal))
            throw new InvalidOperationException("Use a dedicated empty local sfi_v3_test_* database.");

        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(options, connection);
        await using var db = new InventoryDbContext(options.Options);
        Assert.True(await db.Database.CanConnectAsync(), "The independent PostgreSQL fixture is unavailable.");
        await using (var check = new NpgsqlConnection(connection))
        {
            await check.OpenAsync();
            await using var command = new NpgsqlCommand("""
                SELECT count(*) FROM information_schema.tables
                WHERE table_schema IN ('sfi_v3', 'public') AND table_type='BASE TABLE'
                """, check);
            Assert.Equal(0L, (long)(await command.ExecuteScalarAsync())!);
        }
        await db.Database.MigrateAsync();
        Assert.True(await DevelopmentDatabase.SeedAsync(db));

        var clock = new AdjustableClock();
        var logs = new CapturedLogs();
        await using var api = await TestApi.StartAsync("Development", connection, clock, logs);
        using var anonymous = api.CreateClient();
        await ShouldReturnAsync(anonymous, HttpMethod.Get, "/auth/registration-options", null, HttpStatusCode.Conflict);

        var password = FixturePassword();
        var operators = await Task.WhenAll(BootstrapAsync(api, "YöneticiA", password), BootstrapAsync(api, "YöneticiB", password));
        var established = Assert.Single(operators, row => row.Recovery is not null);
        Assert.Single(operators, row => row.Conflict);
        var recovery = established.Recovery!;

        var optionsReply = await ReadAsync<RegistrationOptions>(anonymous, "/auth/registration-options");
        Assert.Equal(6, optionsReply.Roles.Length);
        Assert.DoesNotContain(optionsReply.Roles, role => role.Id == StoreRoles.PrimaryManager);
        var reyon = optionsReply.Locations.Where(location => location.Kind == 2).Select(location => location.Id).ToArray();
        var storage = Assert.Single(optionsReply.Locations, location => location.Kind == 1).Id;
        Assert.Equal(3, reyon.Length);

        using var owner = api.CreateClient();
        var ownerSession = await SignInAsync(owner, established.Name, password, management: true);
        Assert.Equal("manager", ownerSession.Profile.Role.Code);
        Assert.Equal(4, ownerSession.Profile.Locations.Length);
        await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/personnel/login",
            new StaffLogin(established.Name, password), HttpStatusCode.Unauthorized);
        await ShouldReturnAsync(anonymous, HttpMethod.Get, "/staff/requests", null, HttpStatusCode.Unauthorized);
        await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/registrations",
            new RegisterEmployee("Sahte Yönetici", "DeniedOwner", null, 1, reyon[0], password, password), HttpStatusCode.BadRequest);

        var employees = new List<(string Username, StaffRole Role, int Site)>();
        foreach (var role in optionsReply.Roles)
        {
            var site = role.Id == 6 ? storage : reyon[0];
            for (var index = 0; index < 2; index++)
            {
                var username = role.Id == 4 && index == 0 ? "ışık.satıcı" : $"Deneme{role.Id}-{index}";
                await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/registrations",
                    new RegisterEmployee("İş Deneme " + username, username, null, role.Id, site, password, password), HttpStatusCode.Accepted);
                employees.Add((username, role, site));
            }
        }

        await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/registrations",
            new RegisterEmployee("Aynı kullanıcı", "IŞIK.SATICI", null, 4, reyon[0], password, password), HttpStatusCode.Conflict);
        await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/registrations",
            new RegisterEmployee("Konum denemesi", "wrong-location", null, 6, reyon[0], password, password), HttpStatusCode.BadRequest);
        await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/registrations",
            new RegisterEmployee("Diğer reyon", "OtherSite", null, 4, reyon[1], password, password), HttpStatusCode.Accepted);
        await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/personnel/login",
            new StaffLogin("IŞIK.SATICI", password), HttpStatusCode.Forbidden);
        var pending = await ReadAsync<StaffRequest[]>(owner, "/staff/requests");
        var firstSeller = pending.Single(req => req.Username == "ışık.satıcı");
        Assert.Equal(0, firstSeller.Status);

        foreach (var assist in pending.Where(row => row.RequestedRole.Id == 2))
            await AcceptAsync(owner, assist);
        using var assistant = api.CreateClient();
        using var otherAssistant = api.CreateClient();
        var helper = await SignInAsync(assistant, employees.First(e => e.Role.Id == 2).Username, password);
        var otherHelper = await SignInAsync(otherAssistant, employees.Last(e => e.Role.Id == 2).Username, password);
        Assert.DoesNotContain(await ReadAsync<StaffRequest[]>(assistant, "/staff/requests"), req => req.Username == "OtherSite");
        await ShouldReturnAsync(assistant, HttpMethod.Post, $"/staff/requests/{pending.Single(r => r.Username == "OtherSite").Id}/recommendation",
            new RecommendAccount(true, "Deneme"), HttpStatusCode.Forbidden);
        await ShouldReturnAsync(assistant, HttpMethod.Post, $"/staff/requests/{firstSeller.Id}/recommendation",
            new RecommendAccount(true, "Uygun"), HttpStatusCode.NoContent);
        await ShouldReturnAsync(otherAssistant, HttpMethod.Post, $"/staff/requests/{firstSeller.Id}/recommendation",
            new RecommendAccount(false, "Ek inceleme"), HttpStatusCode.NoContent);
        await ShouldReturnAsync(assistant, HttpMethod.Post, $"/staff/requests/{firstSeller.Id}/decision",
            new DecideAccount(true, 4, [reyon[0]], null), HttpStatusCode.Forbidden);
        await ShouldReturnAsync(assistant, HttpMethod.Put, $"/staff/employees/{helper.Profile.Id}/assignment",
            new AssignEmployee(1, [reyon[0]]), HttpStatusCode.Forbidden);
        await ShouldReturnAsync(assistant, HttpMethod.Post, "/staff/delegations",
            new GrantDelegation(helper.Profile.Id, StaffPermissions.Employees, reyon[0], clock.GetUtcNow().AddMinutes(2)), HttpStatusCode.Forbidden);
        await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/management/login",
            new StaffLogin(employees.First(e => e.Role.Id == 2).Username, password), HttpStatusCode.Unauthorized);
        var discussed = (await ReadAsync<StaffRequest[]>(owner, "/staff/requests")).Single(row => row.Id == firstSeller.Id);
        Assert.Equal(2, discussed.Reviews.Length);
        Assert.Equal(0, discussed.Status);

        foreach (var request in pending.Where(row => row.RequestedRole.Id != 2 && row.Username != "OtherSite"))
            await AcceptAsync(owner, request);
        var otherSite = pending.Single(row => row.Username == "OtherSite");
        await ShouldReturnAsync(owner, HttpMethod.Post, $"/staff/requests/{otherSite.Id}/decision",
            new DecideAccount(false, null, null, "Farklı konum"), HttpStatusCode.NoContent);
        await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/personnel/login",
            new StaffLogin("OtherSite", password), HttpStatusCode.Forbidden);
        Console.WriteLine("V3-T06/T07/T08 PASS: two independent accounts per staff role, central approval, pending login and assistant separation.");

        var extra = new GrantDelegation(helper.Profile.Id, StaffPermissions.Employees, reyon[0], clock.GetUtcNow().AddMinutes(2));
        await ShouldReturnAsync(owner, HttpMethod.Post, "/staff/delegations", extra with { Permission = StaffPermissions.Manage }, HttpStatusCode.Forbidden);
        await ShouldReturnAsync(owner, HttpMethod.Post, "/staff/delegations", extra with { LocationId = reyon[1] }, HttpStatusCode.Forbidden);
        await ShouldReturnAsync(owner, HttpMethod.Post, "/staff/delegations", extra with { UserId = ownerSession.Profile.Id }, HttpStatusCode.Forbidden);
        await ShouldReturnAsync(assistant, HttpMethod.Get, "/staff/employees", null, HttpStatusCode.Forbidden);
        await ShouldReturnAsync(owner, HttpMethod.Post, "/staff/delegations", extra, HttpStatusCode.NoContent);
        Assert.Contains((await ReadAsync<StaffProfile>(assistant, "/me")).Permissions, p => p == StaffPermissions.Employees);
        Assert.DoesNotContain((await ReadAsync<StaffProfile>(otherAssistant, "/me")).Permissions, p => p == StaffPermissions.Employees);
        Assert.All(await ReadAsync<EmployeeRow[]>(assistant, "/staff/employees"), row =>
            Assert.All(row.Locations, location => Assert.Equal(reyon[0], location.Id)));
        await ShouldReturnAsync(assistant, HttpMethod.Get, $"/staff/employees?locationId={reyon[1]}", null, HttpStatusCode.Forbidden);
        var delegation = Assert.Single(await ReadAsync<DelegationRow[]>(owner, "/staff/delegations"));
        await ShouldReturnAsync(owner, HttpMethod.Post, $"/staff/delegations/{delegation.Id}/revocation", null, HttpStatusCode.NoContent);
        await ShouldReturnAsync(assistant, HttpMethod.Get, "/staff/employees", null, HttpStatusCode.Forbidden);
        await ShouldReturnAsync(owner, HttpMethod.Post, "/staff/delegations", extra, HttpStatusCode.NoContent);
        clock.Advance(TimeSpan.FromMinutes(3));
        await ShouldReturnAsync(assistant, HttpMethod.Get, "/staff/employees", null, HttpStatusCode.Forbidden);
        Console.WriteLine("V3-T09 PASS: scoped delegation, per-user permissions, no escalation, revoke and expire.");

        using var workstation = api.CreateClient();
        foreach (var row in employees.Where(e => e.Role.Id != 2))
        {
            var session = await SignInAsync(workstation, row.Username, password);
            Assert.Equal(row.Role.Code, session.Profile.Role.Code);
            Assert.Equal(row.Site, Assert.Single(session.Profile.Locations).Id);
        }
        var seller = await SignInAsync(workstation, "IŞIK.SATICI", password);
        await ShouldReturnAsync(owner, HttpMethod.Put, $"/staff/employees/{ownerSession.Profile.Id}/suspension",
            new SetEmployeeSuspension(true), HttpStatusCode.Forbidden);
        await ShouldReturnAsync(owner, HttpMethod.Put, $"/staff/employees/{seller.Profile.Id}/suspension",
            new SetEmployeeSuspension(true), HttpStatusCode.NoContent);
        await ShouldReturnAsync(workstation, HttpMethod.Get, "/me", null, HttpStatusCode.Unauthorized);
        await ShouldReturnAsync(anonymous, HttpMethod.Post, "/auth/refresh",
            new RefreshStaffSession(seller.RefreshToken), HttpStatusCode.Unauthorized);
        await ShouldReturnAsync(owner, HttpMethod.Put, $"/staff/employees/{seller.Profile.Id}/suspension",
            new SetEmployeeSuspension(false), HttpStatusCode.NoContent);

        // A restart must retain the store's sessions, assignments and approval decisions.
        await api.StopAsync();
        await using var restarted = await TestApi.StartAsync("Development", connection, clock, logs);
        using var manager = restarted.CreateClient();
        manager.DefaultRequestHeaders.Authorization = Bearer(ownerSession.AccessToken);
        Assert.Equal(ownerSession.Profile.Id, (await ReadAsync<StaffProfile>(manager, "/me")).Id);
        using var terminal = restarted.CreateClient();
        seller = await SignInAsync(terminal, "IŞIK.SATICI", password);
        var refreshed = await WriteReplyAsync<StaffSession>(terminal, "/auth/refresh", new RefreshStaffSession(seller.RefreshToken));
        Assert.False(refreshed.AccessToken == seller.AccessToken, "Access token must rotate.");
        await ShouldReturnAsync(terminal, HttpMethod.Get, "/me", null, HttpStatusCode.Unauthorized);
        terminal.DefaultRequestHeaders.Authorization = Bearer(refreshed.AccessToken);
        Assert.Equal(seller.Profile.Id, (await ReadAsync<StaffProfile>(terminal, "/me")).Id);
        await ShouldReturnAsync(terminal, HttpMethod.Post, "/auth/refresh",
            new RefreshStaffSession(seller.RefreshToken), HttpStatusCode.Unauthorized);
        await ShouldReturnAsync(terminal, HttpMethod.Get, "/me", null, HttpStatusCode.Unauthorized);
        seller = await SignInAsync(terminal, "IŞIK.SATICI", password);
        clock.Advance(TimeSpan.FromMinutes(11));
        await ShouldReturnAsync(terminal, HttpMethod.Get, "/me", null, HttpStatusCode.Unauthorized);
        refreshed = await WriteReplyAsync<StaffSession>(terminal, "/auth/refresh", new RefreshStaffSession(seller.RefreshToken));
        terminal.DefaultRequestHeaders.Authorization = Bearer(refreshed.AccessToken);
        await ShouldReturnAsync(terminal, HttpMethod.Post, "/auth/logout", null, HttpStatusCode.NoContent);
        await ShouldReturnAsync(terminal, HttpMethod.Get, "/me", null, HttpStatusCode.Unauthorized);
        await ShouldReturnAsync(terminal, HttpMethod.Post, "/auth/refresh",
            new RefreshStaffSession(refreshed.RefreshToken), HttpStatusCode.Unauthorized);
        for (var attempt = 0; attempt < 5; attempt++)
            await ShouldReturnAsync(terminal, HttpMethod.Post, "/auth/personnel/login",
                new StaffLogin("IŞIK.SATICI", FixturePassword()), HttpStatusCode.Unauthorized);
        await ShouldReturnAsync(terminal, HttpMethod.Post, "/auth/personnel/login",
            new StaffLogin("IŞIK.SATICI", password), HttpStatusCode.Unauthorized);
        var bypassUser = employees.First(e => e.Role.Id == 5).Username;
        var changing = await SignInAsync(terminal, bypassUser, password);
        var newPassword = FixturePassword();
        await ShouldReturnAsync(terminal, HttpMethod.Post, "/auth/password",
            new ChangeStaffPassword(password, newPassword, newPassword), HttpStatusCode.NoContent);
        await ShouldReturnAsync(terminal, HttpMethod.Get, "/me", null, HttpStatusCode.Unauthorized);
        await ShouldReturnAsync(terminal, HttpMethod.Post, "/auth/refresh",
            new RefreshStaffSession(changing.RefreshToken), HttpStatusCode.Unauthorized);
        await SignInAsync(terminal, bypassUser, newPassword);
        Console.WriteLine("V3-T10 PASS: role routing contracts, suspension/reactivation, restart, expiry, rotation, replay, logout, password and lockout.");

        ownerSession = await SignInAsync(manager, established.Name, password, management: true);
        using var successor = restarted.CreateClient();
        var successorTicket = await SignInAsync(successor, employees.First(e => e.Role.Id == 2).Username, password);
        await ShouldReturnAsync(manager, HttpMethod.Post, "/staff/authority/transfer",
            new StartManagerTransfer(successorTicket.Profile.Id, FixturePassword()), HttpStatusCode.Unauthorized);
        var offer = await WriteReplyAsync<ManagerTransfer>(manager, "/staff/authority/transfer",
            new StartManagerTransfer(successorTicket.Profile.Id, password));
        await ShouldReturnAsync(terminal, HttpMethod.Post, "/staff/authority/acceptance",
            new AcceptManagerTransfer(offer.Code, newPassword), HttpStatusCode.Forbidden);
        var nextRecovery = await WriteReplyAsync<ManagerRecovery>(successor, "/staff/authority/acceptance",
            new AcceptManagerTransfer(offer.Code, password));
        await ShouldReturnAsync(manager, HttpMethod.Get, "/me", null, HttpStatusCode.Unauthorized);
        await ShouldReturnAsync(successor, HttpMethod.Get, "/me", null, HttpStatusCode.Unauthorized);
        var successorName = employees.First(e => e.Role.Id == 2).Username;
        var currentOwner = await SignInAsync(successor, successorName, password, management: true);
        Assert.Equal(successorTicket.Profile.Id, currentOwner.Profile.Id);
        await ShouldReturnAsync(successor, HttpMethod.Put, $"/staff/employees/{ownerSession.Profile.Id}/suspension",
            new SetEmployeeSuspension(false), HttpStatusCode.Conflict);
        Assert.Equal(1, await db.Set<User>().CountAsync(user => user.RoleId == StoreRoles.PrimaryManager && user.Status == AccountStatus.Active));
        Assert.Equal(1, await db.Set<StoreAuthority>().CountAsync());
        await using var commandConnection = new NpgsqlConnection(connection);
        await commandConnection.OpenAsync();
        await using var invalidManager = new NpgsqlCommand(""" UPDATE sfi_v3."Users" SET "RoleId"=2 WHERE "RoleId"=1 """, commandConnection);
        var constraint = await Assert.ThrowsAsync<PostgresException>(() => invalidManager.ExecuteNonQueryAsync());
        Assert.Equal("23514", constraint.SqlState);
        Console.WriteLine("V3-T11 PASS: owner reauthentication, designated recipient, transactional transfer and database owner protection.");

        var recoveredPassword = FixturePassword();
        using (var scope = restarted.Services.CreateScope())
        {
            var staff = scope.ServiceProvider.GetRequiredService<StaffIdentity>();
            await Assert.ThrowsAsync<StaffFailure>(() =>
                staff.RecoverAsync(successorName, recovery.Code, recoveredPassword, recoveredPassword, default));
        }
        using (var scope = restarted.Services.CreateScope())
        {
            var staff = scope.ServiceProvider.GetRequiredService<StaffIdentity>();
            var replacement = await staff.RecoverAsync(successorName, nextRecovery.Code, recoveredPassword, recoveredPassword, default);
            Assert.False(replacement.Code == nextRecovery.Code, "Recovery must rotate the code.");
        }
        using (var scope = restarted.Services.CreateScope())
        {
            var staff = scope.ServiceProvider.GetRequiredService<StaffIdentity>();
            await Assert.ThrowsAsync<StaffFailure>(() =>
                staff.RecoverAsync(successorName, nextRecovery.Code, recoveredPassword, recoveredPassword, default));
        }
        await ShouldReturnAsync(successor, HttpMethod.Get, "/me", null, HttpStatusCode.Unauthorized);
        await SignInAsync(successor, successorName, recoveredPassword, management: true);
        Assert.Equal(36, await db.Products.CountAsync());
        Assert.Equal(72, await db.Stocks.CountAsync());
        Assert.Equal(72, await db.Movements.CountAsync());
        Assert.Equal(936, await db.Stocks.SumAsync(stock => stock.OnHand));
        Assert.Equal(4, await db.Set<InventoryLocation>().CountAsync());
        Assert.Contains(await ReadAsync<IdentityAuditRow[]>(successor, "/staff/history"), entry => entry.Action == "manager-recovered-by-operator");
        var privateValues = new[] { password, recoveredPassword, newPassword, currentOwner.AccessToken, currentOwner.RefreshToken, recovery.Code,
            refreshed.AccessToken, refreshed.RefreshToken, offer.Code, nextRecovery.Code };
        Assert.True(!logs.ContainsAny(privateValues), "An authentication secret appeared in the server logs.");
        var hashes = await db.Set<User>().AsNoTracking().Select(user => user.PasswordHash).ToListAsync();
        Assert.All(hashes, hash => Assert.False(privateValues.Contains(hash), "Plaintext authentication material was persisted."));
        Assert.All(await db.Set<UserSession>().Select(session => session.AccessHash).ToListAsync(), hash => Assert.Equal(64, hash.Length));
        Assert.All(await db.Set<SessionRefresh>().Select(token => token.Hash).ToListAsync(), hash => Assert.Equal(64, hash.Length));
        Console.WriteLine("V3-T12 PASS: operator recovery, single-use code, audit, no secrets in logs, and unchanged inventory.");

        var limited = HttpStatusCode.OK;
        using var rateProbe = restarted.CreateClient();
        for (var attempt = 0; attempt < 22 && limited != HttpStatusCode.TooManyRequests; attempt++)
        {
            using var response = await rateProbe.PostAsJsonAsync("/api/v1/auth/personnel/login",
                new StaffLogin("UnknownRateFixture", FixturePassword()));
            limited = response.StatusCode;
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, limited);
    }

    private static async Task<(string Name, ManagerRecovery? Recovery, bool Conflict)> BootstrapAsync(TestApi api, string name, string password)
    {
        using var scope = api.Services.CreateScope();
        var identity = scope.ServiceProvider.GetRequiredService<StaffIdentity>();
        try { return (name, await identity.BootstrapAsync("Yönetici Deneme", name, password, password, default), false); }
        catch (StaffFailure error) when (error.Status == 409) { return (name, null, true); }
    }

    private static async Task<StaffSession> SignInAsync(HttpClient client, string name, string password, bool management = false)
    {
        var path = management ? "management" : "personnel";
        var session = await WriteReplyAsync<StaffSession>(client, $"/auth/{path}/login", new StaffLogin(name, password));
        client.DefaultRequestHeaders.Authorization = Bearer(session.AccessToken);
        return session;
    }

    private static Task AcceptAsync(HttpClient client, StaffRequest row) =>
        ShouldReturnAsync(client, HttpMethod.Post, $"/staff/requests/{row.Id}/decision",
            new DecideAccount(true, row.RequestedRole.Id, [row.RequestedLocation!.Id], null), HttpStatusCode.NoContent);

    private static AuthenticationHeaderValue Bearer(string token) => new("Bearer", token);
    private static string FixturePassword() => "F!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    private static async Task<T> ReadAsync<T>(HttpClient client, string path)
    {
        using var response = await client.GetAsync(Prefix + path);
        Assert.True(response.IsSuccessStatusCode, $"GET {path}: {(int)response.StatusCode}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<T> WriteReplyAsync<T>(HttpClient client, string path, object input)
    {
        using var response = await client.PostAsJsonAsync(Prefix + path, input);
        Assert.True(response.IsSuccessStatusCode, $"POST {path}: {(int)response.StatusCode}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task ShouldReturnAsync(HttpClient client, HttpMethod method, string path, object? input, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(method, Prefix + path);
        if (input is not null) request.Content = JsonContent.Create(input);

        using var response = await client.SendAsync(request);
        Assert.True(response.StatusCode == expected, $"{method} {path}: expected {(int)expected}, got {(int)response.StatusCode}");
        if (input is StaffLogin secret)
            Assert.False((await response.Content.ReadAsStringAsync()).Contains(secret.Password, StringComparison.Ordinal),
                "A response contained the request password.");
    }

    internal sealed class StaffPostgresFactAttribute : FactAttribute
    {
        public StaffPostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(DatabaseVariable)))
                Skip = "An independent PostgreSQL identity test database is required.";
        }
    }

    private sealed class AdjustableClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        internal void Advance(TimeSpan by) => _now += by;
    }

    private sealed class CapturedLogs : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _entries = new();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(_entries);
        public void Dispose() { }
        public bool ContainsAny(IEnumerable<string> values) =>
            _entries.Any(line => values.Any(value => line.Contains(value, StringComparison.Ordinal)));

        private sealed class CaptureLogger(ConcurrentQueue<string> entries) : ILogger
        {
            public bool IsEnabled(LogLevel logLevel) => true;
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => entries.Enqueue(formatter(state, exception) + exception);
        }
    }
}
