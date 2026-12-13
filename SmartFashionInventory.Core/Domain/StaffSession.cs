namespace SmartFashionInventory.Core.Domain;

public sealed class UserSession
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public int UserId { get; init; }
    public Guid SecurityStamp { get; init; }
    public required string AccessHash { get; set; }
    public DateTimeOffset AccessExpiresAt { get; set; }
    public DateTimeOffset HardExpiresAt { get; init; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}

public sealed class SessionRefresh
{
    public required string Hash { get; init; }
    public Guid SessionId { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? UsedAt { get; private set; }

    public void Consume(DateTimeOffset now) => UsedAt = now;
}

public sealed class AccountReview
{
    public int RequestId { get; init; }
    public int ReviewerId { get; init; }
    public bool Approve { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset SubmittedAt { get; set; }
}

public sealed class AuthorityTransfer
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public int FromUserId { get; init; }
    public int ToUserId { get; init; }
    public required string CodeHash { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
}
