using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Identity;

internal static class StaffRules
{
    internal const int Manager = StoreRoles.PrimaryManager;
    internal const int Assistant = 2;
    internal static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(10);
    internal static readonly TimeSpan RefreshLifetime = TimeSpan.FromHours(8);
    internal static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(24);
    internal static readonly TimeSpan RecoveryLifetime = TimeSpan.FromDays(180);
    internal static readonly string[] Delegable = [StaffPermissions.Employees, StaffPermissions.History, InventoryPermissions.CatalogRead, InventoryPermissions.InventoryRead, TransferPermissions.Review, PurchasePermissions.Review, SalesPermissions.Review];

    internal static bool IsEmployeeRole(int role) => role != Manager && StoreRoles.All.Any(entry => entry.Id == role);

    internal static bool LocationAllowed(int role, LocationKind kind) => role switch
    {
        3 or 4 or 5 => kind == LocationKind.Department,
        6 => kind == LocationKind.Warehouse,
        2 or 7 => true,
        _ => false
    };

    internal static StaffRole Role(int id)
    {
        var role = StoreRoles.All.Single(item => item.Id == id);
        return new StaffRole(role.Id, role.Code, role.Code == "salesperson" ? "Satış Danışmanı" : role.Name);
    }

    internal static WorkLocation Location(InventoryLocation location) => new(location.Id, location.Name, (int)location.Kind);
}

internal static class StaffToken
{
    internal static string Create() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    internal static bool IsValid(string? token) => token is { Length: 43 }
        && token.All(character => character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_');

    internal static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    internal static bool Matches(string? hash, string? token) =>
        hash is { Length: 64 } && IsValid(token) &&
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(hash), Encoding.ASCII.GetBytes(Hash(token!)));
}

internal sealed class StaffFailure(int status, string code, string title) : Exception(title)
{
    internal int Status { get; } = status;
    internal string Code { get; } = code;

    internal static StaffFailure Invalid(string message) => new(400, "validation", message);
    internal static StaffFailure Denied() => new(403, "forbidden", "Bu işlem için yetkiniz yok.");
    internal static StaffFailure Unauthenticated() => new(401, "invalid_session", "Oturum geçersiz. Lütfen yeniden giriş yapın.");
    internal static StaffFailure Conflict(string message) => new(409, "conflict", message);
    internal static StaffFailure Missing() => new(404, "not_found", "İstenen kayıt bulunamadı.");
}
