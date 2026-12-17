namespace SmartFashionInventory.Contracts;

public static class StoreSetupState
{
    public const string Required = "setup-required";
    public const string Ready = "ready";
    public const string RecoveryRequired = "recovery-required";
}

public sealed record StoreStatus(string State);
public sealed record StoreBrand(string Name, byte[]? Logo);
public sealed record StoreDetails(string Name, string? Phone, string? Email, string? Address, byte[]? Logo, int Version);
public sealed record SaveStoreDetails(string Name, string? Phone, string? Email, string? Address, byte[]? Logo = null,
    bool RemoveLogo = false, int? ExpectedVersion = null);
public sealed record CompleteStoreSetup(string Code, string DisplayName, string Username, string Password,
    string PasswordConfirmation, SaveStoreDetails Store);
