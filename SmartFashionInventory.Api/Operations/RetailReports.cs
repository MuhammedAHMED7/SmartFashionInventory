using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Assistant;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Operations;

internal sealed record RetailEvidence(string Source, string Summary, ReportMetric[] Metrics, ReportPage? Page, RetailAdvice[] Advice);

internal sealed partial class ReportService
{
    private const int RetailRows = 25;

    internal async Task<RetailEvidence> RetailAsync(StaffActor actor, RetailTopicDefinition topic, int[] sites,
        ReportQuery query, string step, CancellationToken stop, string? garment=null) => topic.Code switch
    {
        "sales" or "daily" or "weekly" or "monthly" or "performance" or "profit" or "receipts" or "returns" or "best" or "slow" or "mix" =>
            await RetailSalesAsync(actor, topic.Code, sites, query, step, stop, garment),
        "stock" or "products" or "shortage" or "overstock" or "reservations" or "replenish" =>
            await RetailStockAsync(topic.Code, sites, stop, garment),
        "supplier" => await RetailSupplierAsync(sites, query, stop),
        "demand" => await RetailDemandAsync(sites, query, stop),
        _ => await RetailWorkflowAsync(actor, topic.Code, sites, query, stop)
    };

    private async Task<RetailEvidence> RetailStockAsync(string topic, int[] sites, CancellationToken stop,string? garment)
    {
        var data = db.Stocks.AsNoTracking().Where(x => sites.Contains(x.LocationId));
        if (garment!=null) data=data.Where(x=>x.Product.ProductType.Contains(garment));
        if (topic is "products" or "replenish" or "shortage" or "overstock") data = data.Where(x => x.Product.IsActive);
        data = topic switch
        {
            "products" => data.Where(x => x.OnHand > x.Reserved),
            "shortage" or "replenish" => data.Where(x => x.OnHand - x.Reserved <= x.LowStockThreshold),
            "overstock" => data.Where(x => x.OnHand - x.Reserved >= 3L * (x.LowStockThreshold < 1 ? 1 : x.LowStockThreshold)),
            "reservations" => data.Where(x => x.Reserved > 0),
            _ => data
        };
        var totals = await data.GroupBy(_ => 1).Select(g => new
        {
            Rows = g.Count(), OnHand = g.Sum(x => (long)x.OnHand), Reserved = g.Sum(x => (long)x.Reserved)
        }).SingleOrDefaultAsync(stop);
        var ordered = topic == "overstock"
            ? data.OrderByDescending(x => x.OnHand - x.Reserved)
            : topic is "shortage" or "replenish" ? data.OrderBy(x => x.OnHand - x.Reserved - x.LowStockThreshold)
            : data.OrderBy(x => x.Product.Sku);
        var items = await ordered.ThenBy(x => x.ProductId).ThenBy(x => x.LocationId).Take(RetailRows)
            .Select(x => new
            {
                x.ProductId, x.Product.Name, x.Product.Sku, Location = x.Location.Name, x.OnHand, x.Reserved, x.LowStockThreshold,
                Size = x.Product.SizeOption == null ? x.Product.Size : x.Product.SizeOption.Name,
                Color = x.Product.ColorOption == null ? x.Product.Color : x.Product.ColorOption.Name,
                Price = x.Product.SalePriceKurus
            }).ToArrayAsync(stop);
        var rows = items.Select(x => new ReportRow(x.ProductId, null, null,
            topic == "products" ? $"{x.Name} · {x.Size} / {x.Color}" : x.Name, x.Sku, x.Location,
            topic switch
            {
                "products" => $"{x.Price / 100m:N2} ₺",
                "replenish" => $"Eşik {x.LowStockThreshold:N0} · Öneri {Math.Max(0L, (long)x.LowStockThreshold + 1 - x.OnHand + x.Reserved):N0} adet",
                "shortage" => $"Kritik · Eşik {x.LowStockThreshold:N0}",
                "overstock" => "Yüksek stok sinyali",
                _ => x.OnHand - x.Reserved <= x.LowStockThreshold ? "Kritik" : "Normal"
            }, x.OnHand, x.Reserved, x.OnHand - x.Reserved, null, null, null)).ToArray();
        var summary = topic switch
        {
            "overstock" => "Kullanılabilir stok, yerel kritik eşiğin en az üç katına ulaştığında inceleme sinyali gösterilir. Bu bir kapasite veya talep ölçümü değildir.",
            "replenish" => "Önerilen adet, kullanılabilir stoğu kritik eşiğin bir adet üstüne çıkarır. Bekleyen siparişleri ve raf kapasitesini ayrıca kontrol edin.",
            "products" => "Satışa açık ve stoğu bulunan çeşitler listelenir. Fiyat ve stok, satış sırasında yeniden doğrulanır.",
            _ => "Seçili konumlardaki güncel stok dengeleri gösterilir. Kullanılabilir stok, eldeki miktardan rezerv düşülerek hesaplanır."
        };
        return new("PostgreSQL · Envanter bakiyeleri ve ürün kataloğu", summary,
            [new("SKU / konum kaydı", totals?.Rows ?? 0), new("Mevcut", totals?.OnHand ?? 0),
                new("Rezerve", totals?.Reserved ?? 0), new("Kullanılabilir", (totals?.OnHand ?? 0) - (totals?.Reserved ?? 0))],
            RetailPage(rows, totals?.Rows ?? 0), rows.Length == 0 ? [] :
            [
                new(topic == "replenish" ? "Önerilen miktarı talep açmadan önce operasyon ekranında güncel stokla karşılaştırın."
                    : "Önce tablonun üst sıralarındaki ürünleri konumlarına göre inceleyin.", "Stok tablosu"),
                new("Yerel eşik, rezervasyon ve açık siparişleri birlikte değerlendirin.", "Mevcut · Rezerve · Kullanılabilir")
            ]);
    }

    private async Task<RetailEvidence> RetailSalesAsync(StaffActor actor, string topic, int[] sites, ReportQuery query,
        string step, CancellationToken stop,string? garment)
    {
        var departments = actor.Profile.Role.Code == "department-supervisor";
        var (first, until) = Range(query);
        var sales = departments
            ? from sale in db.Set<RegisterSale>().AsNoTracking()
              where sites.Contains(sale.Order.LocationId)
              join line in db.Set<RegisterSaleLine>() on sale.Id equals line.SaleId
              select new ReportSample
              {
                  Product = line.ProductId, DocumentId = sale.Id, Site = sale.Order.LocationId, At = sale.At,
                  Name = line.Name, Sku = line.Sku, Quantity = line.Quantity, Gross = null, Returned = null
              }
            : Sales(actor, false).Where(x => x.Site.HasValue && sites.Contains(x.Site.Value));
        sales = sales.Where(x => x.At >= first && x.At < until);
        var refunds = Sales(actor, true).Where(x => x.Site.HasValue && sites.Contains(x.Site.Value) && x.At >= first && x.At < until);

        if (topic is "best" or "slow" or "mix")
        {
            var sold = sales.Where(x => x.Product != null).GroupBy(x => x.Product!.Value)
                .Select(g => new { Product = g.Key, Units = g.Sum(x => x.Quantity) });
            var inventory = NoticePolicy.Scope(actor, InventoryPermissions.InventoryRead);
            var inventorySites = actor.IsOwner ? sites : sites.Intersect(inventory).ToArray();
            var stocked = db.Stocks.AsNoTracking().Where(x => inventorySites.Contains(x.LocationId) &&
                x.OnHand > x.Reserved && x.Product.IsActive).Select(x => x.ProductId);
            var products = db.Products.AsNoTracking().Where(p => sold.Any(s => s.Product == p.Id) ||
                topic == "slow" && stocked.Contains(p.Id));
            if(garment!=null) products=products.Where(p=>p.ProductType.Contains(garment));
            var list = from product in products
                       join count in sold on product.Id equals count.Product into stats
                       from count in stats.DefaultIfEmpty()
                       select new
                       {
                           product.Id, product.Sku, product.Name, Units = (long?)count!.Units ?? 0L,
                           Size = product.SizeOption == null ? product.Size : product.SizeOption.Name,
                           Color = product.ColorOption == null ? product.Color : product.ColorOption.Name
                       };
            if (topic == "slow") list = list.Where(x => x.Units <= 2);
            var ordered = topic == "slow" ? list.OrderBy(x => x.Units) : list.OrderByDescending(x => x.Units);
            var number = await list.CountAsync(stop);
            var values = await ordered.ThenBy(x => x.Id).Take(RetailRows).ToArrayAsync(stop);
            var rows = values.Select(x => new ReportRow(x.Id, null, null,
                topic == "mix" ? $"{x.Name} · {x.Size} / {x.Color}" : x.Name, x.Sku, null,
                topic == "slow" ? "Dönemde 0–2 satış" : null, x.Units, 0, null, null, null, null)).ToArray();
            return new("PostgreSQL · Kesinleşmiş satış satırları ve ürün kataloğu",
                topic == "slow" ? "Dönemde 0–2 adet satılan SKU’lar gösterilir. Sıfır satış için yetkili konumda kullanılabilir stok gerekir. Satış adetleri iade düşülmeden gösterilir."
                : actor.Profile.Role.Code=="salesperson" ? "Yalnızca kendi kesinleşmiş satışlarınız gösterilir. İadeler ayrı raporlanır."
                : "Kesinleşmiş satış adetleri SKU bazında sıralanır. İadeler ayrı raporlanır.",
                [new("Uygun SKU", number)], RetailPage(rows, number),
                rows.Length == 0 ? [] : [new("Dönem ve konum kapsamını kontrol ederek ilk sıralardaki çeşitleri inceleyin.", "Satış adedi")]);
        }

        var basis = topic == "returns" ? refunds : sales;
        var documents = await basis.Select(x => x.DocumentId).Distinct().CountAsync(stop);
        var units = await basis.SumAsync(x => x.Quantity, stop);
        var metrics = new List<ReportMetric> { new(topic == "returns" ? "Onaylı iade belgesi" : "Satış fişi", documents), new("Adet", units) };
        if (actor.IsOwner)
        {
            var returned = await refunds.SumAsync(x => x.Returned, stop) ?? 0;
            if (topic != "returns")
            {
                var gross = await sales.SumAsync(x => x.Gross, stop) ?? 0;
                metrics.Add(new("Brüt satış", gross, true));
                metrics.Add(new("Net satış", gross - returned, true));
            }
            metrics.Add(new("Onaylı iade tutarı", returned, true));
        }

        ReportPage page;
        if (topic == "receipts")
        {
            var checkout = NoticePolicy.Scope(actor, SalesPermissions.Checkout);
            var receiptRows = from sale in db.Set<RegisterSale>().AsNoTracking()
                              where (actor.IsOwner || checkout.Contains(sale.Order.LocationId)) &&
                                  sites.Contains(sale.Order.LocationId) && sale.At >= first && sale.At < until
                              join slip in db.Set<SaleSlip>() on sale.Id equals slip.SaleId
                              orderby sale.At descending, sale.Id descending
                              select new
                              {
                                  sale.At, slip.Number, slip.Location,
                                  Quantity = sale.Lines.Sum(line => (long)line.Quantity),
                                  Gross = actor.IsOwner ? (long?)sale.GrossKurus : null
                              };
            var rows = await receiptRows.Take(RetailRows).ToArrayAsync(stop);
            page = RetailPage(rows.Select(x => new ReportRow(0, x.At, x.Number, "Satış fişi", null, x.Location, null,
                x.Quantity, 0, null, x.Gross, null, null)).ToArray(), documents, actor.IsOwner);
        }
        else
        {
            var daily = actor.IsOwner ? await DayTotalsAsync(basis, stop) : await RetailDailyCountsAsync(basis, stop);
            var returnedDaily = actor.IsOwner && topic != "returns" ? await DayTotalsAsync(refunds, stop) : [];
            var series = daily.Concat(returnedDaily.Select(x => x with { Quantity = 0 })).GroupBy(x => step switch
            {
                "week" => x.Day.AddDays(-(((int)x.Day.DayOfWeek + 6) % 7)),
                "month" => new DateTime(x.Day.Year, x.Day.Month, 1),
                _ => x.Day
            }).OrderByDescending(g => g.Key).ToArray();
            page = RetailPage(series.Take(RetailRows).Select(g => new ReportRow(0, null, null, g.Key.ToString("dd.MM.yyyy", Turkish),
                null, null, step switch { "week" => "Hafta başlangıcı", "month" => "Ay başlangıcı", _ => "Gün" }, g.Sum(x => x.Quantity),
                0, null, actor.IsOwner && topic != "returns" ? g.Sum(x => x.Gross) : null, actor.IsOwner ? g.Sum(x => x.Returned) : null,
                actor.IsOwner && topic != "returns" ? g.Sum(x => x.Gross - x.Returned) : null)).ToArray(), series.Length, actor.IsOwner);
        }
        var summary = topic switch
        {
            "profit" => "Kâr hesaplanamıyor. Satılan malların maliyetini satışa bağlayan bir maliyet defteri yok. Net satış, kâr anlamına gelmez.",
            "returns" => "Yalnız onaylanmış iadeler, onay tarihine göre sayılır.",
            _ => "Kesinleşmiş satışlar fiş tarihine göre sayılır. Net satış hesaplanıyorsa seçilen dönemde onaylanan iadeler brüt satıştan düşülür."
        };
        return new("PostgreSQL · Kesinleşmiş satışlar ve onaylı iadeler", summary, metrics.ToArray(), page,
            documents == 0 ? [] : [new("Farklı dönemleri kıyaslarken aynı konum kapsamını ve dönem uzunluğunu kullanın.", "Dönem tablosu"),
                new("İade tarihinin asıl satış tarihinden farklı olabileceğini göz önünde bulundurun.", "Onaylı iadeler")]);
    }

    private static Task<Daily[]> RetailDailyCountsAsync(IQueryable<ReportSample> values, CancellationToken stop) =>
        values.Where(x => x.At != null).Select(x => new { Local = x.At!.Value.UtcDateTime.AddHours(3), x.Quantity })
            .GroupBy(x => new { x.Local.Year, x.Local.Month, x.Local.Day })
            .Select(g => new Daily(new DateTime(g.Key.Year, g.Key.Month, g.Key.Day), g.Sum(x => x.Quantity), 0, 0)).ToArrayAsync(stop);

    private static ReportPage RetailPage(ReportRow[] rows, int count, bool financial = false) =>
        new(rows, count, 1, RetailRows, financial, count > rows.Length);
}
