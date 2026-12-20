namespace SmartFashionInventory.Contracts;

public enum NoticeLevel { Information = 1, Success, Warning, Critical, ActionRequired }
public sealed record NoticeRow(int Id, string Kind, string Title, string Body, NoticeLevel Level, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);
public sealed record NoticeDocument(string Title, string Reference, string Summary, string? Path);
public sealed record NoticeCount(int Unread);

public sealed record ReportType(string Code, string Label, bool Financial);
public sealed record ReportOptions(ReportType[] Reports, WorkLocation[] Locations, ReportChoice[] Categories, ReportChoice[] Suppliers,
    ReportChoice[] Employees, ReportChoice[] Departments = null!);
public sealed record ReportChoice(int Id, string Name);
public sealed record ReportRow(int Id, DateTimeOffset? At, string? Reference, string? Name, string? Sku, string? Location, string? Status,
    long Quantity, long Reserved, long? Available, long? GrossKurus, long? ReturnedKurus, long? NetKurus);
public sealed record ReportPage(ReportRow[] Rows, int Total, int Page, int PageSize, bool Financial, bool Truncated = false, StoreBrand? Brand = null);
public sealed record ReportMetric(string Label, long Value, bool Money = false);
public sealed record TrendPoint(string Label, long Value);
public sealed record OperationsDashboard(ReportMetric[] Metrics, ReportType[] Charts);

public sealed record PopularItem(int Id, string Name, string Sku, long Units, long PriceKurus, bool HasImage);
public sealed record WorkspaceOverview(ReportMetric[] Today, TrendPoint[] Week, TrendPoint[] Categories,
    PopularItem[] Popular, string[] Activity);
