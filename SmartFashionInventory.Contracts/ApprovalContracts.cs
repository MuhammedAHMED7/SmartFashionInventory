namespace SmartFashionInventory.Contracts;

public sealed record ApprovalRow(string Number, string Kind, string Applicant, string Role, string Location,
    DateTimeOffset Requested, DateTimeOffset? Decided, string? Reviewer, string Status, string? Reason);

public static class ApprovalLabels
{
    public static readonly string[] Kinds = ["Çalışan başvurusu", "Satış", "İade", "Satın alma", "Stok düzeltme",
        "Stok transferi", "Mal kabulü", "Reyon teslimi"];
    public static readonly string[] States = ["Bekleyen", "Onaylanan", "Reddedilen"];
}
