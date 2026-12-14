using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Operations;

internal sealed class ReportSample
{
    public int Id { get; init; }
    public int DocumentId { get; init; }
    public DateTimeOffset? At { get; init; }
    public int? Site { get; init; }
    public int? OtherSite { get; init; }
    public int? Product { get; init; }
    public int? Category { get; init; }
    public int? Supplier { get; init; }
    public int? Employee { get; init; }
    public string? Reference { get; init; }
    public string? Name { get; init; }
    public string? Sku { get; init; }
    public string? Location { get; init; }
    public string? Kind { get; init; }
    public int State { get; init; }
    public long Quantity { get; init; }
    public long Reserved { get; init; }
    public long? Available { get; init; }
    public long? Gross { get; init; }
    public long? Returned { get; init; }
}

internal sealed partial class ReportService
{
    private IQueryable<ReportSample> Inventory(StaffActor actor, string report)
    {
        var sites = NoticePolicy.Scope(actor, InventoryPermissions.InventoryRead);
        if (report == "movements")
            return db.Movements.AsNoTracking().Where(m => sites.Contains(m.LocationId)).Select(m => new ReportSample
            {
                Id = m.Id, At = m.OccurredAt, Site = m.LocationId, Product = m.ProductId, Category = m.Stock.Product.CategoryId,
                Employee = m.ActorUserId, Reference = m.Reference, Name = m.Stock.Product.Name, Sku = m.Stock.Product.Sku,
                Location = m.Stock.Location.Name, State = (int)m.Kind, Quantity = m.Delta, Available = m.After,
                DocumentId = 0, OtherSite = null, Supplier = null, Kind = null, Reserved = 0,
                Gross = null, Returned = null
            });
        var stocks = db.Stocks.AsNoTracking().Where(s => sites.Contains(s.LocationId));
        if (report == "critical-stock") stocks = stocks.Where(s => s.OnHand - s.Reserved <= s.LowStockThreshold);
        if (report == "reserved-stock") stocks = stocks.Where(s => s.Reserved > 0);
        return stocks.Select(s => new ReportSample
        {
            Id = s.ProductId, Site = s.LocationId, Product = s.ProductId, Category = s.Product.CategoryId, Name = s.Product.Name,
            Sku = s.Product.Sku, Location = s.Location.Name, Quantity = s.OnHand, Reserved = s.Reserved,
            Available = s.OnHand - s.Reserved, State = s.OnHand - s.Reserved <= s.LowStockThreshold ? 1 : 0,
            DocumentId = 0, At = null, OtherSite = null, Supplier = null, Employee = null,
            Reference = null, Kind = null, Gross = null, Returned = null
        });
    }

    private IQueryable<ReportSample> Transfers(StaffActor actor, string report)
    {
        var department = NoticePolicy.Scope(actor, TransferPermissions.Request);
        var warehouse = NoticePolicy.Scope(actor, TransferPermissions.Warehouse);
        var review = NoticePolicy.Scope(actor, TransferPermissions.Review);
        var requests = db.Set<StockRequest>().AsNoTracking().Where(r => actor.IsOwner ||
            (r.Status != StockRequestState.Draft || r.RequestedBy == actor.User.Id) && (department.Contains(r.ToLocationId) ||
                warehouse.Contains(r.FromLocationId) || review.Contains(r.FromLocationId) || review.Contains(r.ToLocationId)));
        if (report == "pending-transfers") requests = requests.Where(r => r.Status == StockRequestState.Pending);
        if (report is "shipments" or "deliveries" or "transfer-differences")
        {
            var operation = report == "shipments" ? StockWorkflowAction.Ship : report == "deliveries"
                ? StockWorkflowAction.Receive : StockWorkflowAction.ReportDifference;
            return from request in requests
                   join batch in db.Set<StockTransfer>().AsNoTracking().Where(b => b.Kind == operation) on request.Id equals batch.RequestId
                   join line in db.Set<StockTransferLine>().AsNoTracking() on batch.Id equals line.StockTransferId
                   join item in db.Set<StockRequestLine>() on line.RequestLineId equals item.Id
                   join site in db.Set<InventoryLocation>() on request.ToLocationId equals site.Id
                   select new ReportSample
                   {
                       Id = line.Id, DocumentId = request.Id, At = batch.At, Site = request.FromLocationId, OtherSite = request.ToLocationId,
                       Product = item.ProductId, Category = item.Product.CategoryId, Employee = batch.ActorId, Reference = batch.Reference,
                       Name = item.Product.Name, Sku = item.Product.Sku, Location = site.Name, Quantity = line.Quantity,
                       State = (int)request.Status,
                       Supplier = null, Kind = null, Reserved = 0, Available = null, Gross = null,
                       Returned = null
                   };
        }
        var values = from request in requests
                     join item in db.Set<StockRequestLine>().AsNoTracking() on request.Id equals item.RequestId
                     join site in db.Set<InventoryLocation>() on request.ToLocationId equals site.Id
                     let transit = item.Shipped - item.Received - item.Returned - item.WrittenOff
                     where report != "in-transit" || transit > 0
                     select new ReportSample
                     {
                         Id = item.Id, DocumentId = request.Id, At = request.UpdatedAt, Site = request.FromLocationId,
                         OtherSite = request.ToLocationId, Product = item.ProductId, Category = item.Product.CategoryId,
                         Employee = request.RequestedBy, Reference = request.Number, Name = item.Product.Name, Sku = item.Product.Sku,
                         Location = site.Name, State = (int)request.Status, Quantity = report == "in-transit" ? transit : item.Requested,
                         Reserved = item.Approved - item.Shipped - item.Cancelled,
                         Supplier = null, Kind = null, Available = null, Gross = null, Returned = null
                     };
        return values;
    }

    private IQueryable<ReportSample> Purchasing(StaffActor actor, string report)
    {
        var buyer = NoticePolicy.Scope(actor, PurchasePermissions.Manage);
        var depot = NoticePolicy.Scope(actor, PurchasePermissions.Receive);
        var review = NoticePolicy.Scope(actor, PurchasePermissions.Review);
        var orders = db.Set<PurchaseOrder>().AsNoTracking().Where(o => actor.IsOwner ||
            buyer.Contains(o.WarehouseId) && (o.Status != PurchaseState.Draft || o.CreatedBy == actor.User.Id) ||
            review.Contains(o.WarehouseId) && o.Status != PurchaseState.Draft ||
            depot.Contains(o.WarehouseId) && (o.Status == PurchaseState.Approved || o.Status == PurchaseState.Ordered ||
                o.Status == PurchaseState.PartlyReceived || o.Status == PurchaseState.Completed ||
                o.Status == PurchaseState.Cancelled && o.ApprovedBy != null));
        if (report == "suppliers")
            return db.Set<Supplier>().AsNoTracking().Select(x => new ReportSample
            {
                Id = x.Id, Supplier = x.Id, At = x.CreatedAt, Reference = x.Code, Name = x.Company, State = x.IsActive ? 1 : 0,
                DocumentId = 0, Site = null, OtherSite = null, Product = null, Category = null,
                Employee = null, Sku = null, Location = null, Kind = null, Quantity = 0,
                Reserved = 0, Available = null, Gross = null, Returned = null
            });
        if (report is "purchase-receipts" or "purchase-amounts" or "purchase-trend")
            return from order in orders
                   join receipt in db.Set<PurchaseReceipt>().AsNoTracking() on order.Id equals receipt.OrderId
                   join line in db.Set<PurchaseReceiptLine>().AsNoTracking() on receipt.Id equals line.ReceiptId
                   join item in db.Set<PurchaseOrderLine>().AsNoTracking() on line.OrderLineId equals item.Id
                   select new ReportSample
                   {
                       Id = line.Id, DocumentId = order.Id, Site = receipt.WarehouseId, Supplier = receipt.SupplierId,
                       At = receipt.ReceivedAt, Employee = receipt.ReceivedBy, Product = item.ProductId, Category = item.Product.CategoryId,
                       Reference = receipt.Document, Name = item.Product.Name, Sku = item.Product.Sku, Location = order.Warehouse.Name,
                       State = (int)order.Status, Quantity = line.Quantity, Gross = actor.IsOwner ? line.Quantity * line.UnitCostKurus : null,
                       OtherSite = null, Kind = null, Reserved = 0, Available = null, Returned = null
                   };
        if (report == "pending-purchases") orders = orders.Where(o => o.Status == PurchaseState.Pending);
        return from order in orders
               join item in db.Set<PurchaseOrderLine>().AsNoTracking() on order.Id equals item.OrderId
               select new ReportSample
               {
                   Id = item.Id, DocumentId = order.Id, Site = order.WarehouseId, Supplier = order.SupplierId,
                   At = order.CreatedAt, Employee = order.CreatedBy, Product = item.ProductId, Category = item.Product.CategoryId,
                   Reference = order.Number, Name = item.Product.Name, Sku = item.Product.Sku, Location = order.Warehouse.Name,
                   State = (int)order.Status, Quantity = item.Requested, Available = item.Approved - item.Received - item.Cancelled,
                   Gross = actor.IsOwner ? item.Approved * item.UnitCostKurus : null,
                   OtherSite = null, Kind = null, Reserved = 0, Returned = null
               };
    }

    private IQueryable<ReportSample> Sales(StaffActor actor, bool refunds)
    {
        var checkout = NoticePolicy.Scope(actor, SalesPermissions.Checkout);
        var sell = NoticePolicy.Scope(actor, SalesPermissions.Sell);
        var review = NoticePolicy.Scope(actor, SalesPermissions.Review);
        var posted = db.Set<RegisterSale>().AsNoTracking().Where(s => actor.IsOwner || checkout.Contains(s.Order.LocationId) ||
            review.Contains(s.Order.LocationId) || sell.Contains(s.Order.LocationId) && s.Order.SellerId == actor.User.Id);
        if (refunds)
            return from sale in posted
                   join line in db.Set<SaleRefundLine>().AsNoTracking() on sale.Id equals line.SaleId
                   join refund in db.Set<SaleRefund>().AsNoTracking().Where(r => r.Status == RefundState.Approved) on line.RefundId equals refund.Id
                   join product in db.Products on line.SaleLine.ProductId equals product.Id
                   select new ReportSample
                   {
                       Id = line.Id, DocumentId = refund.Id, Site = sale.Order.LocationId, At = refund.UpdatedAt, Employee = refund.DecidedBy,
                       Product = product.Id, Category = product.CategoryId, Reference = refund.Number, Name = line.SaleLine.Name,
                       Sku = line.SaleLine.Sku, Location = sale.Order.Location.Name, Quantity = line.Quantity, State = (int)line.Condition,
                       Returned = actor.IsOwner ? line.Quantity * line.SaleLine.UnitKurus : null,
                       OtherSite = null, Supplier = null, Kind = null, Reserved = 0, Available = null,
                       Gross = null
                   };
        return from sale in posted
               join line in db.Set<RegisterSaleLine>().AsNoTracking() on sale.Id equals line.SaleId
               join slip in db.Set<SaleSlip>() on sale.Id equals slip.SaleId
               join product in db.Products on line.ProductId equals product.Id
               select new ReportSample
               {
                   Id = line.Id, DocumentId = sale.Id, Site = sale.Order.LocationId, At = sale.At, Employee = sale.CashierId,
                   Product = product.Id, Category = product.CategoryId, Reference = slip.Number, Name = line.Name,
                   Sku = line.Sku, Location = slip.Location, Quantity = line.Quantity, Gross = actor.IsOwner ? line.Quantity * line.UnitKurus : null,
                   OtherSite = null, Supplier = null, Kind = null, State = 0, Reserved = 0,
                   Available = null, Returned = null
               };
    }

    private IQueryable<ReportSample> Administration(StaffActor actor, string report)
    {
        var employees = NoticePolicy.Scope(actor, StaffPermissions.Employees);
        var reviews = NoticePolicy.Scope(actor, StaffPermissions.Review).Select(x => (int?)x).ToArray();
        var history = NoticePolicy.Scope(actor, StaffPermissions.History).Select(x => (int?)x).ToArray();
        return report switch
        {
            "employees" => from assignment in db.Set<UserLocationAssignment>().AsNoTracking()
                           where actor.IsOwner || employees.Contains(assignment.LocationId)
                           join user in db.Set<User>() on assignment.UserId equals user.Id
                           join role in db.Set<RoleDefinition>() on user.RoleId equals role.Id
                           join site in db.Set<InventoryLocation>() on assignment.LocationId equals site.Id
                           select new ReportSample
                           {
                               Id = user.Id, Site = site.Id, Employee = user.Id, Name = user.DisplayName, Location = site.Name,
                               State = (int)user.Status, Kind = role.Name,
                               DocumentId = 0, At = null, OtherSite = null, Product = null, Category = null,
                               Supplier = null, Reference = null, Sku = null, Quantity = 0, Reserved = 0,
                               Available = null, Gross = null, Returned = null
                           },
            "pending-staff" => from request in db.Set<EmployeeRequest>().AsNoTracking()
                               where request.Status == EmployeeRequestStatus.Pending &&
                                 (actor.IsOwner || reviews.Contains(request.RequestedLocationId))
                               join user in db.Set<User>() on request.ApplicantUserId equals user.Id
                               select new ReportSample
                               {
                                   Id = request.Id, DocumentId = request.Id, Site = request.RequestedLocationId, Employee = user.Id,
                                   At = request.RequestedAt, Name = user.DisplayName, Kind = "Onay Bekliyor",
                                   OtherSite = null, Product = null, Category = null, Supplier = null, Reference = null,
                                   Sku = null, Location = null, State = 0, Quantity = 0, Reserved = 0,
                                   Available = null, Gross = null, Returned = null
                               },
            "permission-history" => from grant in db.Set<UserPermission>().AsNoTracking()
                                    join user in db.Set<User>() on grant.UserId equals user.Id
                                    join permission in db.Set<Permission>() on grant.PermissionId equals permission.Id
                                    select new ReportSample
                                    {
                                        Id = grant.Id, Site = grant.LocationId, Employee = user.Id, Name = user.DisplayName,
                                        Reference = permission.Code, At = grant.RevokedAt ?? grant.GrantedAt,
                                        Kind = grant.RevokedAt == null ? "Verildi" : "Kaldırıldı",
                                        DocumentId = 0, OtherSite = null, Product = null, Category = null, Supplier = null,
                                        Sku = null, Location = null, State = 0, Quantity = 0, Reserved = 0,
                                        Available = null, Gross = null, Returned = null
                                    },
            _ => db.AuditLogs.AsNoTracking().Where(x => actor.IsOwner || history.Contains(x.LocationId)).Select(x => new ReportSample
            {
                Id = x.Id, Site = x.LocationId, Employee = x.ActorUserId, At = x.OccurredAt, Reference = x.Reference,
                Name = x.Action, Kind = "Denetim",
                DocumentId = 0, OtherSite = null, Product = null, Category = null, Supplier = null,
                Sku = null, Location = null, State = 0, Quantity = 0, Reserved = 0,
                Available = null, Gross = null, Returned = null
            })
        };
    }
}
