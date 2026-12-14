namespace SmartFashionInventory.Core.Domain;

public sealed class NoticeOutbox : Entity
{
    public int? AuditId { get; init; }
    public required string Action { get; init; }
    public required string Reference { get; init; }
    public int? SiteId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? MaterializedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int Attempts { get; set; }
    public string? ErrorCode { get; set; }
}

public enum NoticeAudience { Staff = 1, Account, Inventory, TransferDraft, Transfer, PurchaseReview, Purchase, Sale, Refund }

public sealed class Notice : Entity
{
    public int OutboxId { get; init; }
    public NoticeAudience Audience { get; init; }
    public int DocumentId { get; init; }
    public int? OwnerId { get; init; }
    public int? PrimarySite { get; init; }
    public int? SecondarySite { get; init; }
    public required string Kind { get; init; }
    public required string Title { get; init; }
    public required string Body { get; init; }
    public required string Reference { get; init; }
    public string? Path { get; init; }
    public int Level { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class NoticeRecipient
{
    public int NoticeId { get; init; }
    public Notice Notice { get; init; } = null!;
    public int UserId { get; init; }
    public DateTimeOffset? ReadAt { get; set; }
}
