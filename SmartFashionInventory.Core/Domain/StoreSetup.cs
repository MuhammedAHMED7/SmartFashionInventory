namespace SmartFashionInventory.Core.Domain;

public sealed class StoreSetupGrant
{
    public const int SingletonId = 1;
    public int Id { get; init; } = SingletonId;
    public string? CodeHash { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? ConsumedAt { get; private set; }

    public void Issue(string hash, DateTimeOffset expiresAt) =>
        (CodeHash, ExpiresAt, ConsumedAt) = (hash, expiresAt, null);

    public void Consume(DateTimeOffset now) => (CodeHash, ExpiresAt, ConsumedAt) = (null, null, now);
}

public sealed class StoreSettings
{
    public const int SingletonId = 1;
    public const string DefaultName = "SmartFashionInventory";
    public int Id { get; init; } = SingletonId;
    public string Name { get; private set; } = DefaultName;
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? Address { get; private set; }
    public byte[]? Logo { get; private set; }
    public int Version { get; private set; }

    public void Update(string name, string? phone, string? email, string? address, byte[]? logo, bool removeLogo)
    {
        (Name, Phone, Email, Address) = (name, phone, email, address);
        if (logo is not null || removeLogo)
            Logo = logo;
        Version++;
    }
}
