using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Operations;

internal sealed class NoticeFactory(InventoryDbContext db)
{
    internal async Task<Notice?> CreateAsync(NoticeOutbox item, CancellationToken stop)
    {
        var action = item.Action;
        var reference = item.Reference;
        if (action.StartsWith("account-", StringComparison.Ordinal) || action.StartsWith("request-", StringComparison.Ordinal) ||
            action.StartsWith("employee-", StringComparison.Ordinal))
        {
            if (!LastId(reference, out var user)) return null;
            var review = action is "account-requested" or "request-approval-recommended" or "request-rejection-recommended";
            if (!review) return Make(NoticeAudience.Account, user, user, item.SiteId, null, null, "Hesap işlemi");
            var request = await db.Set<EmployeeRequest>().AsNoTracking().SingleOrDefaultAsync(x => x.ApplicantUserId == user, stop);
            return request is null ? null : Make(NoticeAudience.Staff, request.Id, user, item.SiteId, null,
                $"/staff/requests/{request.Id}", $"Personel başvurusu #{request.Id}");
        }
        if (action.StartsWith("inventory-", StringComparison.Ordinal))
        {
            if (!LastId(reference, out var id)) return null;
            if (action == "inventory-low")
                return Make(NoticeAudience.Inventory, id, null, item.SiteId, null,
                    $"/inventory/{item.SiteId}/balances/{id}", $"Ürün #{id}");
            var adjustment = await db.Set<InventoryAdjustment>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, stop);
            return adjustment is null ? null : Make(NoticeAudience.Inventory, id, adjustment.RequestedBy, adjustment.LocationId,
                null, $"/inventory/{adjustment.LocationId}/balances/{adjustment.ProductId}", $"Stok düzeltmesi #{id}");
        }
        if (action.StartsWith("transfer-", StringComparison.Ordinal))
        {
            var request = await db.Set<StockRequest>().AsNoTracking().SingleOrDefaultAsync(x => x.Number == reference, stop);
            return request is null ? null : Make(action == "transfer-create" ? NoticeAudience.TransferDraft : NoticeAudience.Transfer,
                request.Id, request.RequestedBy, request.FromLocationId, request.ToLocationId, $"/stock-requests/{request.Id}", request.Number);
        }
        if (action.StartsWith("purchase-", StringComparison.Ordinal))
        {
            var order = await db.Set<PurchaseOrder>().AsNoTracking().SingleOrDefaultAsync(x => x.Number == reference, stop);
            return order is null ? null : Make(action is "purchase-submit" or "purchase-recommend" or "purchase-reject"
                ? NoticeAudience.PurchaseReview : NoticeAudience.Purchase, order.Id, order.CreatedBy, order.WarehouseId, null,
                $"/purchase-orders/{order.Id}", order.Number);
        }
        if (action.StartsWith("sales-", StringComparison.Ordinal))
        {
            if (reference.StartsWith("refund:", StringComparison.Ordinal) && LastId(reference, out var refundId))
            {
                var details = await (from refund in db.Set<SaleRefund>()
                                     join sale in db.Set<RegisterSale>() on refund.SaleId equals sale.Id
                                     where refund.Id == refundId
                                     select new { refund.CreatedBy, sale.Order.LocationId, refund.Number }).SingleOrDefaultAsync(stop);
                return details is null ? null : Make(NoticeAudience.Refund, refundId, details.CreatedBy, details.LocationId, null,
                    $"/sales/returns/{refundId}", details.Number ?? $"İade talebi #{refundId}");
            }
            var orders = db.Set<SaleOrder>().AsNoTracking();
            var order = action == "sales-confirm"
                ? await (from slip in db.Set<SaleSlip>() join sale in db.Set<RegisterSale>() on slip.SaleId equals sale.Id
                         join o in orders on sale.OrderId equals o.Id where slip.Number == reference select o).SingleOrDefaultAsync(stop)
                : await orders.SingleOrDefaultAsync(o => o.Number == reference, stop);
            return order is null ? null : Make(NoticeAudience.Sale, order.Id, order.SellerId, order.LocationId, null,
                $"/sales/requests/{order.Id}", reference);
        }
        return null;

        Notice Make(NoticeAudience audience, int document, int? owner, int? site, int? other, string? path, string label)
        {
            var (title, importance) = Message(action);
            return new Notice
            {
                OutboxId = item.Id, Audience = audience, DocumentId = document, OwnerId = owner, PrimarySite = site,
                SecondarySite = other, Path = path, Reference = label, CreatedAt = item.CreatedAt,
                Kind = action, Title = title, Body = action == "account-requested"
                    ? "Yeni bir personel başvurusu onayınızı bekliyor." : $"{title}. Belge: {label}.", Level = (int)importance
            };
        }
    }

    private static bool LastId(string text, out int id) => int.TryParse(text.AsSpan(text.LastIndexOf(':') + 1), out id) && id > 0;

    private static (string, NoticeLevel) Message(string action) => action switch
    {
        "account-requested" => ("Yeni Personel Başvurusu", NoticeLevel.ActionRequired),
        "request-approval-recommended" or "request-rejection-recommended" => ("Personel başvurusu için öneri", NoticeLevel.Information),
        "request-approved" => ("Personel hesabı onaylandı", NoticeLevel.Success),
        "request-rejected" => ("Personel hesabı reddedildi", NoticeLevel.Warning),
        "employee-assigned" => ("Görev veya iş konumu güncellendi", NoticeLevel.Information),
        "employee-suspended" => ("Hesap askıya alındı", NoticeLevel.Warning),
        "employee-reactivated" => ("Hesap yeniden etkinleştirildi", NoticeLevel.Success),
        "inventory-low" => ("Kritik stok sınırı", NoticeLevel.Critical),
        "inventory-adjustment-requested" => ("Stok düzeltmesi incelenecek", NoticeLevel.ActionRequired),
        "inventory-adjustment-approved" => ("Stok düzeltmesi onaylandı", NoticeLevel.Success),
        "inventory-adjustment-rejected" => ("Stok düzeltmesi reddedildi", NoticeLevel.Warning),
        "transfer-create" => ("Stok talebi oluşturuldu", NoticeLevel.Information),
        "transfer-submit" => ("Stok talebi onay bekliyor", NoticeLevel.ActionRequired),
        "transfer-approved" => ("Stok talebi onaylandı", NoticeLevel.Success),
        "transfer-part-approved" => ("Stok talebi kısmen onaylandı", NoticeLevel.Information),
        "transfer-rejected" => ("Stok talebi reddedildi", NoticeLevel.Warning),
        "transfer-prepare" => ("Stok talebi hazırlanıyor", NoticeLevel.Information),
        "transfer-ship" => ("Stok sevkiyatı kaydedildi", NoticeLevel.Information),
        "transfer-ship-partial" => ("Kısmi stok sevkiyatı kaydedildi", NoticeLevel.Information),
        "transfer-receive" => ("Teslimat tamamlandı", NoticeLevel.Success),
        "transfer-receive-partial" => ("Kısmi teslimat alındı", NoticeLevel.Success),
        "transfer-reportdifference" => ("Transfer miktar farkı", NoticeLevel.Warning),
        "transfer-cancel" => ("Stok talebi iptal edildi", NoticeLevel.Warning),
        "purchase-submit" => ("Satın alma onay bekliyor", NoticeLevel.ActionRequired),
        "purchase-recommend" => ("Satın alma önerisi kaydedildi", NoticeLevel.Information),
        "purchase-approve" => ("Satın alma onaylandı", NoticeLevel.Success),
        "purchase-reject" => ("Satın alma reddedildi", NoticeLevel.Warning),
        "purchase-receive" => ("Mal kabul tamamlandı", NoticeLevel.Success),
        "purchase-receive-partial" => ("Kısmi mal kabul kaydedildi", NoticeLevel.Success),
        "purchase-reportdifference" => ("Mal kabul farkı bildirildi", NoticeLevel.Warning),
        "sales-send" => ("Satış talebi kasada bekliyor", NoticeLevel.ActionRequired),
        "sales-confirm" => ("Satış tamamlandı", NoticeLevel.Success),
        "sales-review-required" => ("Satış yeniden incelenecek", NoticeLevel.Warning),
        "sales-cancel" or "sales-reject" => ("Satış talebi kapatıldı", NoticeLevel.Warning),
        "sales-openreturn" => ("İade talebi onay bekliyor", NoticeLevel.ActionRequired),
        "sales-recommendreturn" => ("İade önerisi kaydedildi", NoticeLevel.Information),
        "sales-approvereturn" => ("İade onaylandı", NoticeLevel.Success),
        "sales-rejectreturn" => ("İade reddedildi", NoticeLevel.Warning),
        _ => ("İşlem güncellendi", NoticeLevel.Information)
    };
}
