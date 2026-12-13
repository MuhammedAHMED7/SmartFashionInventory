namespace SmartFashionInventory.Core.Domain;

public sealed record RoleDefinition(int Id, string Code, string Name);

public static class StoreRoles
{
    public const int PrimaryManager = 1;

    public static IReadOnlyList<RoleDefinition> All { get; } = Array.AsReadOnly(new[]
    {
        new RoleDefinition(PrimaryManager, "manager", "Mağaza Yöneticisi"),
        new RoleDefinition(2, "assistant-manager", "Yönetici Yardımcısı"),
        new RoleDefinition(3, "department-supervisor", "Reyon Sorumlusu"),
        new RoleDefinition(4, "salesperson", "Satıcı"),
        new RoleDefinition(5, "cashier", "Kasiyer"),
        new RoleDefinition(6, "warehouse-supervisor", "Depo Sorumlusu"),
        new RoleDefinition(7, "purchasing-officer", "Satın Alma Görevlisi")
    });
}

public enum AccountStatus { Pending, Active, Suspended, Rejected }
public enum EmployeeRequestStatus { Pending, Approved, Rejected }

public sealed class User
{
    public int Id { get; private set; }
    public required string DisplayName { get; init; }
    public required string Username { get; init; }
    public required string NormalizedUsername { get; init; }
    public string? WorkEmail { get; init; }
    public required string PasswordHash { get; init; }
    public AccountStatus Status { get; private set; }
    public int? RoleId { get; private set; }
    public Guid SecurityStamp { get; private set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
}

public sealed class Permission
{
    public int Id { get; private set; }
    public required string Code { get; init; }
    public bool OwnerOnly { get; init; }
    public bool Delegable { get; init; }
}

public sealed class RolePermission
{
    public int RoleId { get; init; }
    public int PermissionId { get; init; }
}

public sealed class UserPermission
{
    public int Id { get; private set; }
    public int UserId { get; init; }
    public int PermissionId { get; init; }
    public int? LocationId { get; init; }
    public int GrantedByUserId { get; init; }
    public DateTimeOffset GrantedAt { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
    public DateTimeOffset? RevokedAt { get; private set; }
}

public sealed class UserLocationAssignment
{
    public int UserId { get; init; }
    public int LocationId { get; init; }
}

public sealed class EmployeeRequest
{
    public int Id { get; private set; }
    public int ApplicantUserId { get; init; }
    public int RequestedRoleId { get; init; }
    public EmployeeRequestStatus Status { get; private set; }
    public DateTimeOffset RequestedAt { get; init; }
    public int? DecidedByUserId { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? DecisionReason { get; private set; }
}

public sealed class StoreAuthority
{
    public const int SingletonId = 1;
    public int Id { get; init; } = SingletonId;
    public int ManagerUserId { get; init; }
}
