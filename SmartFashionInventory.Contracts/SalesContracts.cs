namespace SmartFashionInventory.Contracts;

public static class SalesPermissions
{
    public const string Sell = "sales.request";
    public const string Checkout = "sales.checkout";
    public const string Review = "sales.review";
    public const string DecideReturn = "sales.return.decide";
}

public enum SaleStatus { Draft = 1, Queued, NeedsReview, Completed, Cancelled, Rejected }
public enum ReturnStatus { Pending = 1, Approved, Rejected }
public enum ReturnCondition { Sellable = 1, Damaged }
public enum SalesAction { Create = 1, Edit, Send, Confirm, Reject, Cancel, OpenReturn, RecommendReturn, ApproveReturn, RejectReturn }

public sealed record SaleProduct(int Id, string Sku, string Name, string? Barcode, string Size, string Color,
    long PriceKurus, int Available, bool HasImage);
public sealed record SaleQuantity(int ProductId, int Quantity);
public sealed record SaveSaleRequest(uint? ExpectedVersion, int LocationId, SaleQuantity[] Lines);
public sealed record SaleCommand(uint ExpectedVersion, string? Reason = null, bool? RecommendApproval = null);
public sealed record SaleRequestRow(int Id, string Number, int LocationId, string Location, string Seller, SaleStatus Status,
    long EstimatedKurus, DateTimeOffset UpdatedAt, int? SaleId);
public sealed record SaleRequestItem(int ProductId, string Sku, string Name, string Size, string Color, int Quantity,
    long QuotedKurus, long CurrentKurus, int QuotedAvailable, int Available, bool Active, bool Changed, bool HasImage);
public sealed record SaleHistory(SalesAction Action, string Employee, DateTimeOffset At, string? Note, bool? Recommendation);
public sealed record SaleRequestDetail(SaleRequestRow Request, uint Version, SaleRequestItem[] Items, SaleHistory[] History, SalesAction[] Actions);
public sealed record SaleResult(int RequestId, SaleStatus Status, int EventId, uint Version, int? SaleId, string? ReceiptNumber,
    int? ReturnId, ReturnStatus? ReturnState);

public sealed record SoldItem(int Id, int ProductId, string Sku, string Name, string Size, string Color, int Quantity,
    long UnitKurus, long TotalKurus, int Returned);
public sealed record ReturnLineInput(int SaleLineId, int Quantity, ReturnCondition Condition);
public sealed record OpenSaleReturn(ReturnLineInput[] Lines, string Reason);
public sealed record SaleReturnItem(int SaleLineId, string Sku, string Name, int Quantity, ReturnCondition Condition, long UnitKurus, long TotalKurus);
public sealed record SaleReturnRow(int Id, int SaleId, string ReceiptNumber, string? Number, string Location, string Employee, ReturnStatus Status,
    long TotalKurus, DateTimeOffset CreatedAt);
public sealed record SaleReturnDetail(SaleReturnRow Return, uint Version, string Reason, SaleReturnItem[] Items, SaleHistory[] History, SalesAction[] Actions);
public sealed record SaleReceipt(int SaleId, int RequestId, string Number, string StoreName, DateTimeOffset SoldAt, string Seller,
    string Cashier, string Location, long GrossKurus, long ReturnedKurus, long NetKurus, SoldItem[] Items, SaleReturnRow[] Returns, bool CanRequestReturn);
