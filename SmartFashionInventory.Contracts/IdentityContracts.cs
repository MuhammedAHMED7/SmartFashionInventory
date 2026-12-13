namespace SmartFashionInventory.Contracts;

public static class StaffPermissions
{
    public const string Review = "requests.review";
    public const string Recommend = "requests.recommend";
    public const string Employees = "employees.read";
    public const string History = "history.read";
    public const string Manage = "employees.manage";
    public const string Delegate = "permissions.manage";
}

public sealed record StaffRole(int Id, string Code, string Name);
public sealed record WorkLocation(int Id, string Name, int Kind);
public sealed record RegistrationOptions(StaffRole[] Roles, WorkLocation[] Locations);
public sealed record RegisterEmployee(string DisplayName, string Username, string? WorkEmail,
    int RequestedRoleId, int RequestedLocationId, string Password, string PasswordConfirmation);
public sealed record StaffLogin(string Username, string Password);
public sealed record RefreshStaffSession(string RefreshToken);
public sealed record ChangeStaffPassword(string CurrentPassword, string NewPassword, string PasswordConfirmation);

public sealed record StaffProfile(int Id, string DisplayName, StaffRole Role, WorkLocation[] Locations, string[] Permissions);
public sealed record StaffSession(string AccessToken, DateTimeOffset AccessExpiresAt, string RefreshToken, StaffProfile Profile);
public sealed record IdentityProblem(string Code, string Title);

public sealed record EmployeeRow(int Id, string DisplayName, string Username, string? WorkEmail, int Status,
    int? RoleId, string? RoleName, WorkLocation[] Locations);
public sealed record RequestReview(int ReviewerId, string ReviewerName, bool RecommendApproval, string Reason,
    DateTimeOffset SubmittedAt);
public sealed record StaffRequest(int Id, int ApplicantId, string DisplayName, string Username, string? WorkEmail,
    StaffRole RequestedRole, WorkLocation? RequestedLocation, int Status, RequestReview[] Reviews);
public sealed record RecommendAccount(bool Approve, string Reason);
public sealed record DecideAccount(bool Approve, int? RoleId, int[]? LocationIds, string? Reason);
public sealed record AssignEmployee(int RoleId, int[] LocationIds);
public sealed record SetEmployeeSuspension(bool Suspended);
public sealed record DelegationRow(int Id, int UserId, string Permission, int LocationId,
    DateTimeOffset GrantedAt, DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt);
public sealed record GrantDelegation(int UserId, string Permission, int LocationId, DateTimeOffset ExpiresAt);
public sealed record IdentityAuditRow(DateTimeOffset OccurredAt, string Action, int? ActorUserId, int? LocationId, string Reference);
public sealed record StartManagerTransfer(int UserId, string CurrentPassword);
public sealed record AcceptManagerTransfer(string Code, string CurrentPassword);
public sealed record ManagerTransfer(string Code, DateTimeOffset ExpiresAt);
public sealed record ManagerRecovery(string Code, DateTimeOffset ExpiresAt);
