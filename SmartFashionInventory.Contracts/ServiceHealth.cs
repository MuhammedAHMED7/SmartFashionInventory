namespace SmartFashionInventory.Contracts;

public sealed record ServiceHealth(string Status)
{
    public const string Healthy = "healthy";
    public const string Unavailable = "unavailable";

    public const string LivePath = "/health/live";
    public const string ReadyPath = "/health/ready";
}
