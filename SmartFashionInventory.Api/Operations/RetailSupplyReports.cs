using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Operations;

internal sealed partial class ReportService
{
    private async Task<RetailEvidence> RetailWorkflowAsync(StaffActor actor, string topic, int[] sites,
        ReportQuery query, CancellationToken stop)
    {
        var (first, until) = Range(query);
        if (topic == "review")
        {
            var count = await Administration(actor, "pending-staff").CountAsync(x => x.Site.HasValue && sites.Contains(x.Site.Value), stop);
            return new("PostgreSQL · Bekleyen personel başvuruları", "Yetkili konumlardaki bekleyen başvuruların özeti. Başvuru ayrıntıları Çalışanlar ekranındadır.",
                [new("Bekleyen başvuru", count)], null,
                count > 0 ? [new("Başvuruları Çalışanlar ekranında yetkiniz dahilinde inceleyin.", "Bekleyen başvuru")] : []);
        }
        var code = topic == "purchase" ? "purchases" : topic;
        var data = topic switch
        {
            "purchase" => Purchasing(actor, code),
            "shipments" => Transfers(actor, code),
            _ => Inventory(actor, code)
        };
        data = data.Where(x => x.At >= first && x.At < until &&
            (x.Site.HasValue && sites.Contains(x.Site.Value) || x.OtherSite.HasValue && sites.Contains(x.OtherSite.Value)));
        var countRows = await data.CountAsync(stop);
        var quantity = await data.SumAsync(x => x.Quantity, stop);
        var metric = new List<ReportMetric> { new("Satır", countRows), new(topic == "movements" ? "Net hareket" : "Adet", quantity) };
        if (topic == "shipments")
        {
            var pending = await Transfers(actor, "pending-transfers")
                .Where(x => (x.Site.HasValue && sites.Contains(x.Site.Value)) || (x.OtherSite.HasValue && sites.Contains(x.OtherSite.Value)))
                .Select(x => x.DocumentId).Distinct().CountAsync(stop);
            metric.Add(new("Şu anda bekleyen talep", pending));
        }
        var def = Definition(actor, code);
        var rows = await data.OrderByDescending(x => x.At).ThenByDescending(x => x.Id).Take(RetailRows).ToArrayAsync(stop);
        return new(topic switch
            {
                "purchase" => "PostgreSQL · Satın alma siparişleri",
                "shipments" => "PostgreSQL · Depo sevkiyatları ve stok talepleri",
                _ => "PostgreSQL · Stok hareket defteri"
            }, topic == "shipments" ? "Sevkiyat satırları seçili dönemdendir. Bekleyen talep sayısı güncel durumu gösterir."
                : "Yetkili konumların seçili dönem kayıtları gösterilir.",
            metric.ToArray(), RetailPage(rows.Select(x => Row(def, x, false)).ToArray(), countRows),
            countRows == 0 ? [] : [new("Güncel belge durumunu ilgili çalışma alanında doğrulayın.", "Dönem tablosu")]);
    }

    private async Task<RetailEvidence> RetailSupplierAsync(int[] sites, ReportQuery query, CancellationToken stop)
    {
        var (first, until) = Range(query);
        var received = from receipt in db.Set<PurchaseReceipt>().AsNoTracking()
                       where sites.Contains(receipt.WarehouseId) && receipt.ReceivedAt >= first && receipt.ReceivedAt < until
                       join supplier in db.Set<Supplier>() on receipt.SupplierId equals supplier.Id
                       join line in db.Set<PurchaseReceiptLine>() on receipt.Id equals line.ReceiptId
                       join item in db.Set<PurchaseOrderLine>() on line.OrderLineId equals item.Id
                       group line by new { supplier.Id, supplier.Company, item.ProductId, item.Product.Sku } into g
                       select new { g.Key, Units = g.Sum(x => (long)x.Quantity), Cost = g.Sum(x => x.Quantity * x.UnitCostKurus) };
        var total = await received.CountAsync(stop);
        var entries = await received.OrderBy(x => x.Key.Sku).ThenBy(x => x.Key.ProductId).ThenBy(x => x.Key.Id)
            .Take(RetailRows).ToArrayAsync(stop);
        var rows = entries.Select(x => new ReportRow(0, null, null, x.Key.Company, x.Key.Sku, null,
            $"Ort. {(x.Cost / (100m * x.Units)).ToString("N2", Turkish)} ₺ / adet", x.Units, 0, null, x.Cost, null, null)).ToArray();
        return new("PostgreSQL · Mal kabul satırları ve tedarikçiler",
            "Birim maliyet, kabul edilen miktarla ağırlıklandırılır. Aynı SKU satırlarını fiyat ve teslimat koşullarıyla birlikte karşılaştırın.",
            [new("Tedarikçi / SKU çifti", total)], RetailPage(rows, total, financial: true),
            rows.Length == 0 ? [] : [new("Ağırlıklı maliyeti aynı SKU’nun diğer tedarikçileriyle karşılaştırın.", "Ortalama birim maliyet")]);
    }

    private async Task<RetailEvidence> RetailDemandAsync(int[] sites, ReportQuery query, CancellationToken stop)
    {
        var (first, until) = Range(query);
        var shipments = from request in db.Set<StockRequest>().AsNoTracking()
                        where sites.Contains(request.FromLocationId)
                        join batch in db.Set<StockTransfer>() on request.Id equals batch.RequestId
                        where batch.Kind == StockWorkflowAction.Ship && batch.At >= first && batch.At < until
                        join line in db.Set<StockTransferLine>() on batch.Id equals line.StockTransferId
                        select new ReportSample { At = batch.At, Quantity = line.Quantity };
        var daily = await RetailDailyCountsAsync(shipments, stop);
        var weeks = daily.Select(x => x.Day.AddDays(-(((int)x.Day.DayOfWeek + 6) % 7))).Distinct().Count();
        var days = (until - first).Days;
        var total = daily.Sum(x => x.Quantity);
        var metrics = new List<ReportMetric> { new("Sevk edilen adet", total), new("Hareket görülen hafta", weeks) };
        var sufficient = days >= 28 && weeks >= 4;
        if (sufficient) metrics.Add(new("7 günlük çıkış tahmini (adet)", (long)Math.Round(total * 7m / days, MidpointRounding.AwayFromZero)));
        return new("PostgreSQL · Yetkili depoların sevk satırları",
            sufficient
                ? "Tahmin, gözlenen günlük depo çıkış ortalamasının yedi katıdır. Müşteri talebini, sezon etkisini veya eksik kayıtları ölçmez."
                : "Tahmin için en az 28 gün ve dört farklı haftada gerçekleşmiş sevkiyat gerekir. Bu dönem için yalnız gözlenen adetler gösterilir.",
            metrics.ToArray(), null, sufficient ? [new("Tahmini mevcut rezerv ve açık alım siparişleriyle birlikte değerlendirin.", "7 günlük çıkış tahmini")] : []);
    }
}
