using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Operations;

internal sealed class ReportQuery
{
    [FromQuery] public DateOnly? From { get; set; }
    [FromQuery] public DateOnly? To { get; set; }
    [FromQuery] public int? LocationId { get; set; }
    [FromQuery] public int? DepartmentId { get; set; }
    [FromQuery] public int? ProductId { get; set; }
    [FromQuery] public string? Sku { get; set; }
    [FromQuery] public int? CategoryId { get; set; }
    [FromQuery] public int? SupplierId { get; set; }
    [FromQuery] public int? EmployeeId { get; set; }
    [FromQuery] public int? State { get; set; }
    [FromQuery] public int? Page { get; set; }
}

internal static class ReportEndpoints
{
    internal static void MapReports(this WebApplication app)
    {
        var routes = app.MapGroup("/api/v1/reports").RequireAuthorization();
        routes.MapGet("/options", (HttpContext h, ReportService svc, CancellationToken stop) => svc.OptionsAsync(StaffEndpoints.Hash(h), stop));
        routes.MapGet("/overview", (HttpContext h, ReportService svc, CancellationToken stop) =>
            svc.OverviewAsync(StaffEndpoints.Hash(h), stop));
        routes.MapGet("/dashboard", (HttpContext h, ReportService svc, [AsParameters] ReportQuery q, CancellationToken stop) =>
            svc.DashboardAsync(StaffEndpoints.Hash(h), q, stop));
        routes.MapGet("/{report}", (HttpContext h, ReportService svc, string report, [AsParameters] ReportQuery q, CancellationToken stop) =>
            svc.PageAsync(StaffEndpoints.Hash(h), report, q, false, stop));
        routes.MapGet("/{report}/trend", (HttpContext h, ReportService svc, string report, [AsParameters] ReportQuery q, CancellationToken stop) =>
            svc.TrendAsync(StaffEndpoints.Hash(h), report, q, stop));
        routes.MapGet("/{report}/export", async (HttpContext h, ReportService svc, string report, string format,
            [AsParameters] ReportQuery q, CancellationToken stop) =>
        {
            if (format is not ("csv" or "xlsx" or "pdf")) throw StaffFailure.Invalid("Dışa aktarma biçimi geçersiz.");
            var data = await svc.PageAsync(StaffEndpoints.Hash(h), report, q, true, stop);
            return format switch
            {
                "csv" => Results.File(ReportExport.Csv(data), "text/csv; charset=utf-8", report + ".csv"),
                "xlsx" => Results.File(ReportExport.Excel(data), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", report + ".xlsx"),
                _ => Results.Ok(data with { Brand = await svc.ExportBrandAsync(stop) })
            };
        });
    }
}

internal sealed partial class ReportService(InventoryDbContext db, StaffIdentity identity, TimeProvider clock)
{
    internal Task<StoreBrand> ExportBrandAsync(CancellationToken stop) => identity.ShopBrandAsync(stop);

    private const int Size = 50;
    private const int ExportSize = 1000;
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly ReportDefinition[] Definitions =
    [
        new("stock", "Stok Durumu Raporu", "stock"),
        new("critical-stock", "Kritik Stok Raporu", "stock"),
        new("movements", "Stok Hareketleri Raporu", "stock"),
        new("stock-by-location", "Konuma Göre Stok", "stock", Group: "location"),
        new("in-transit", "Yoldaki Ürünler", "transfer"),
        new("reserved-stock", "Rezerve Stok", "stock"),
        new("transfers", "Stok Talepleri Raporu", "transfer"),
        new("pending-transfers", "Bekleyen Talepler", "transfer"),
        new("shipments", "Sevkiyat Raporu", "transfer"),
        new("deliveries", "Teslimat Raporu", "transfer"),
        new("transfer-differences", "Miktar Farkları", "transfer"),
        new("purchases", "Satın Alma Raporu", "purchase"),
        new("suppliers", "Tedarikçi Raporu", "supplier"),
        new("pending-purchases", "Bekleyen Siparişler", "purchase"),
        new("purchase-receipts", "Mal Kabul Raporu", "purchase"),
        new("purchase-amounts", "Satın Alma Tutarları", "purchase", Financial: true),
        new("purchase-trend", "Satın Alma Trendi", "purchase", Financial: true, Group: "period"),
        new("sales", "Satış Raporu", "sales"),
        new("sales-daily", "Günlük Satışlar", "sales", Financial: true, Group: "net"),
        new("sales-weekly", "Haftalık Satışlar", "sales", Financial: true, Group: "net"),
        new("sales-monthly", "Aylık Satışlar", "sales", Financial: true, Group: "net"),
        new("sales-by-product", "Ürüne Göre Satışlar", "sales", Financial: true, Group: "product"),
        new("sales-by-location", "Konuma Göre Satışlar", "sales", Financial: true, Group: "location"),
        new("sales-by-category", "Kategoriye Göre Satış", "sales", Financial: true, Group: "category"),
        new("returns", "İade Raporu", "sales"),
        new("return-trend", "İade Trendi", "sales", Financial: true, Group: "period"),
        new("net-sales", "Net Satışlar", "sales", Financial: true, Group: "net"),
        new("employees", "Çalışanlar", "employees"),
        new("pending-staff", "Bekleyen Onaylar", "review"),
        new("audit", "İşlem Geçmişi", "history"),
        new("permission-history", "Yetkilendirme Geçmişi", "manager")
    ];

    internal async Task<ReportOptions> OptionsAsync(string hash, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var groups = Definitions.Where(def => Allowed(actor, def)).Select(x => x.ToContract()).ToArray();
        var categories = await db.Set<Category>().AsNoTracking().OrderBy(x => x.Name).Select(x => new ReportChoice(x.Id, x.Name)).ToArrayAsync(stop);
        var suppliers = groups.Any(x => x.Code == "suppliers")
            ? await db.Set<Supplier>().AsNoTracking().OrderBy(x => x.Company).Select(x => new ReportChoice(x.Id, x.Company)).Take(500).ToArrayAsync(stop)
            : [];
        var employees = actor.IsOwner ? await db.Set<User>().AsNoTracking().OrderBy(x => x.DisplayName)
            .Select(x => new ReportChoice(x.Id, x.DisplayName)).Take(500).ToArrayAsync(stop) : [];
        var sites = actor.Profile.Locations.Select(x => x.Id).ToArray();
        // Name each filter by the counters this employee can actually access.
        var counters = await db.Set<InventoryLocation>().AsNoTracking().Where(x => sites.Contains(x.Id) && x.DepartmentId != null)
            .OrderBy(x => x.Name).Select(x => new { Department = x.DepartmentId!.Value, x.Name }).ToArrayAsync(stop);
        var departments = counters.GroupBy(x => x.Department)
            .Select(g => new ReportChoice(g.Key, string.Join(" / ", g.Select(x => x.Name)))).ToArray();
        return new ReportOptions(groups, actor.Profile.Locations, categories, suppliers, employees, departments);
    }

    internal async Task<ReportPage> PageAsync(string hash, string report, ReportQuery q, bool export, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var def = Definition(actor, report);
        var page = q.Page ?? 1;
        if (page is < 1 or > 100_000) throw StaffFailure.Invalid("Sayfa geçersiz.");
        var size = export ? ExportSize : Size;
        var offset = export ? 0 : (page - 1) * size;
        var values = await FilterAsync(actor, def, q, stop);
        var financial = actor.IsOwner && def.GroupName is "sales" or "purchase";
        if (def.Group is "net" or "period")
        {
            var periods = await PeriodsAsync(actor, def, q, values, stop);
            return new ReportPage(periods.Skip(offset).Take(size).ToArray(), periods.Length, export ? 1 : page, size,
                financial, export && periods.Length > size);
        }

        if (def.Group is "location" or "product" or "category")
        {
            var groups = def.Group switch
            {
                "location" => values.GroupBy(x => new { Key = x.Site, Label = x.Location }),
                "product" => values.GroupBy(x => new { Key = x.Product, Label = x.Sku }),
                _ => values.GroupBy(x => new { Key = x.Category, Label = (string?)null })
            };
            var count = await groups.CountAsync(stop);
            var grouped = await groups.Select(g => new
            {
                g.Key.Key, g.Key.Label, Count = g.Sum(x => x.Quantity), Reserved = g.Sum(x => x.Reserved),
                Available = g.Sum(x => x.Available ?? 0L), Gross = g.Sum(x => x.Gross ?? 0L)
            }).OrderByDescending(x => x.Count).ThenBy(x => x.Key).Skip(offset).Take(size).ToArrayAsync(stop);
            var labels = def.Group == "category" ? await db.Set<Category>().AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name, stop) : [];
            var data = grouped.Select(g => new ReportRow(g.Key ?? 0, null, null,
                def.Group == "category" && g.Key is int category ? labels.GetValueOrDefault(category) : g.Label,
                def.Group == "product" ? g.Label : null, def.Group == "location" ? g.Label : null, null,
                g.Count, g.Reserved, def.GroupName == "stock" ? g.Available : null,
                financial ? g.Gross : null, null, null)).ToArray();
            return new ReportPage(data, count, export ? 1 : page, size, financial, export && count > size);
        }

        var total = await values.CountAsync(stop);
        var rows = await values.OrderByDescending(x => x.At).ThenByDescending(x => x.Id).ThenBy(x => x.Site)
            .Skip(offset).Take(size).ToArrayAsync(stop);
        return new ReportPage(rows.Select(x => Row(def, x, financial)).ToArray(), total, export ? 1 : page, size,
            financial, export && total > size);
    }

    internal async Task<TrendPoint[]> TrendAsync(string hash, string report, ReportQuery q, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var def = Definition(actor, report);
        if (def.Group is null) throw StaffFailure.Invalid("Bu rapor grafik desteklemiyor.");
        var data = await PageAsync(hash, report, q, false, stop);
        return data.Rows.Select(x => new TrendPoint(x.Name ?? x.Location ?? "—", def.Group switch
        {
            "net" => x.NetKurus ?? 0, "period" when report == "return-trend" => x.ReturnedKurus ?? 0,
            _ => def.Financial ? x.GrossKurus ?? 0 : x.Quantity
        })).ToArray();
    }

    internal async Task<OperationsDashboard> DashboardAsync(string hash, ReportQuery q, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var metrics = new List<ReportMetric>();
        var inventorySites = NoticePolicy.Scope(actor, InventoryPermissions.InventoryRead);
        if (inventorySites.Length > 0)
        {
            var inventory = await FilterAsync(actor, Definition(actor, "stock"), q, stop);
            var totals = await inventory.GroupBy(_ => 1).Select(g => new
            {
                OnHand = g.Sum(x => x.Quantity), Reserved = g.Sum(x => x.Reserved),
                ActiveSkus = g.Select(x => x.Product).Distinct().Count(),
                Low = g.Where(x => x.State == 1).Select(x => x.Product).Distinct().Count()
            }).SingleOrDefaultAsync(stop);
            var products = actor.IsOwner && q.LocationId is null ? db.Products.AsNoTracking() :
                db.Products.AsNoTracking().Where(p => inventory.Any(x => x.Product == p.Id));
            metrics.Add(new("Toplam Ürün", await products.Select(x => x.StyleCode).Distinct().CountAsync(stop)));
            metrics.Add(new("Aktif SKU", await products.CountAsync(x => x.IsActive, stop)));
            metrics.Add(new("Mevcut Stok", totals?.OnHand ?? 0));
            metrics.Add(new("Rezerve Stok", totals?.Reserved ?? 0));
            metrics.Add(new("Kullanılabilir Stok", (totals?.OnHand ?? 0) - (totals?.Reserved ?? 0)));
            metrics.Add(new("Kritik Stok", totals?.Low ?? 0));
        }
        if (Allowed(actor, Definitions.Single(d => d.Code == "transfers")))
        {
            var transit = await FilterAsync(actor, Definition(actor, "in-transit"), q, stop);
            var pending = await FilterAsync(actor, Definition(actor, "pending-transfers"), q, stop, current: true);
            metrics.Add(new("Yoldaki Ürünler", await transit.SumAsync(x => x.Quantity, stop)));
            metrics.Add(new("Bekleyen Stok Talepleri", await pending.Select(x => x.DocumentId).Distinct().CountAsync(stop)));
        }
        if (Allowed(actor, Definitions.Single(d => d.Code == "purchases")))
        {
            var pending = await FilterAsync(actor, Definition(actor, "pending-purchases"), q, stop, current: true);
            metrics.Add(new("Bekleyen Satın Alma", await pending.Select(x => x.DocumentId).Distinct().CountAsync(stop)));
            var ready = await FilterAsync(actor, Definition(actor, "purchases"), q, stop, current: true);
            metrics.Add(new("Bekleyen Mal Kabul", await ready.Where(x => x.State == (int)PurchaseState.Ordered ||
                x.State == (int)PurchaseState.PartlyReceived).Select(x => x.DocumentId).Distinct().CountAsync(stop)));
        }
        if (actor.IsOwner)
        {
            var gross = await (await FilterAsync(actor, Definition(actor, "sales"), q, stop)).SumAsync(x => x.Gross, stop) ?? 0;
            var refunds = await (await FilterAsync(actor, Definition(actor, "returns"), q, stop)).SumAsync(x => x.Returned, stop) ?? 0;
            metrics.Add(new("Brüt Satış", gross, true));
            metrics.Add(new("İade Tutarı", refunds, true));
            metrics.Add(new("Net Satış", gross - refunds, true));
        }
        if (!actor.IsOwner && actor.Profile.Permissions.Any(x => x is SalesPermissions.Sell or SalesPermissions.Checkout))
        {
            var sites = NoticePolicy.Scope(actor, SalesPermissions.Checkout);
            var selling = NoticePolicy.Scope(actor, SalesPermissions.Sell);
            var requests = db.Set<SaleOrder>().Where(x => sites.Contains(x.LocationId) || x.SellerId == actor.User.Id &&
                selling.Contains(x.LocationId));
            if (q.LocationId is int location) requests = requests.Where(x => x.LocationId == location);
            metrics.Add(new("Kasada Bekleyen Talepler", await requests.CountAsync(x => x.Status == CheckoutState.Queued, stop)));
        }
        if (Allowed(actor, Definitions.Single(d => d.Code == "pending-staff")))
        {
            var pending = await FilterAsync(actor, Definition(actor, "pending-staff"), q, stop, current: true);
            metrics.Add(new("Bekleyen Personel Onayları", await pending.CountAsync(stop)));
        }
        var visible = db.Set<Notice>().Where(NoticePolicy.Visible(actor));
        metrics.Add(new("Okunmamış Bildirimler", await db.Set<NoticeRecipient>().CountAsync(r => r.UserId == actor.User.Id &&
            r.ReadAt == null && visible.Any(n => n.Id == r.NoticeId), stop)));
        return new OperationsDashboard(metrics.ToArray(), Definitions.Where(x => x.Group is not null && Allowed(actor, x)).Select(x => x.ToContract()).ToArray());
    }

    private async Task<IQueryable<ReportSample>> FilterAsync(StaffActor actor, ReportDefinition def, ReportQuery q, CancellationToken stop, bool current = false)
    {
        var scopes = ReportSites(actor, def.GroupName);
        if (q.EmployeeId.HasValue && !actor.IsOwner || q.LocationId is int location && !scopes.Contains(location))
            throw StaffFailure.Denied();
        int[]? departmentSites = null;
        if (q.DepartmentId is int department)
        {
            departmentSites = await db.Set<InventoryLocation>().Where(l => scopes.Contains(l.Id) && l.DepartmentId == department)
                .Select(l => l.Id).ToArrayAsync(stop);
            if (departmentSites.Length == 0) throw StaffFailure.Denied();
        }
        var source = def.GroupName switch
        {
            "stock" => Inventory(actor, def.Code),
            "transfer" => Transfers(actor, def.Code),
            "purchase" or "supplier" => Purchasing(actor, def.Code),
            "sales" => Sales(actor, def.Code is "returns" or "return-trend"),
            _ => Administration(actor, def.Code)
        };
        var (from, until) = Range(q);
        if (!current && def.Code is not ("employees" or "suppliers" or "stock" or "stock-by-location" or "critical-stock" or "reserved-stock" or "in-transit"))
            source = source.Where(x => x.At >= from && x.At < until);
        if (q.LocationId is int site) source = source.Where(x => x.Site == site || x.OtherSite == site);
        if (departmentSites is not null) source = source.Where(x => departmentSites.Contains(x.Site ?? 0) || departmentSites.Contains(x.OtherSite ?? 0));
        if (q.ProductId is int product) source = source.Where(x => x.Product == product);
        if (q.CategoryId is int category) source = source.Where(x => x.Category == category);
        if (q.SupplierId is int supplier) source = source.Where(x => x.Supplier == supplier);
        if (q.EmployeeId is int employee) source = source.Where(x => x.Employee == employee);
        if (q.State is int state) source = source.Where(x => x.State == state);
        if (q.Sku?.Trim() is { Length: > 0 } term)
        {
            if (term.Length > 64) throw StaffFailure.Invalid("SKU filtresi geçersiz.");
            var sku = term.ToUpperInvariant();
            source = source.Where(x => x.Sku != null && x.Sku.Contains(sku));
        }
        return source;
    }

    private async Task<ReportRow[]> PeriodsAsync(StaffActor actor, ReportDefinition def, ReportQuery q, IQueryable<ReportSample> values, CancellationToken stop)
    {
        var booked = await DayTotalsAsync(values, stop);
        var refunds = def.Group == "net" ? await DayTotalsAsync(await FilterAsync(actor, Definition(actor, "returns"), q, stop), stop) : [];
        return booked.Concat(refunds.Select(x => x with { Quantity = -x.Quantity })).GroupBy(x => def.Code switch
        {
            "sales-weekly" => x.Day.AddDays(-(((int)x.Day.DayOfWeek + 6) % 7)),
            "sales-monthly" => new DateTime(x.Day.Year, x.Day.Month, 1),
            _ => x.Day
        }).OrderByDescending(g => g.Key).Select(g =>
        {
            var gross = g.Sum(x => x.Gross);
            var returned = g.Sum(x => x.Returned);
            return new ReportRow(0, new DateTimeOffset(g.Key, TimeSpan.FromHours(3)), null, g.Key.ToString("d", Turkish),
                null, null, null, g.Sum(x => x.Quantity), 0, null, gross, returned, def.Group == "net" ? gross - returned : null);
        }).ToArray();
    }

    private sealed record Daily(DateTime Day, long Quantity, long Gross, long Returned);
    private static Task<Daily[]> DayTotalsAsync(IQueryable<ReportSample> values, CancellationToken stop) =>
        values.Where(x => x.At != null).Select(x => new
        {
            Local = x.At!.Value.UtcDateTime.AddHours(3), x.Quantity, x.Gross, x.Returned
        }).GroupBy(x => new { x.Local.Year, x.Local.Month, x.Local.Day })
            .Select(g => new Daily(new DateTime(g.Key.Year, g.Key.Month, g.Key.Day),
                g.Sum(x => x.Quantity), g.Sum(x => x.Gross ?? 0), g.Sum(x => x.Returned ?? 0))).ToArrayAsync(stop);

    private (DateTimeOffset From, DateTimeOffset Until) Range(ReportQuery q)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Istanbul).DateTime);
        var first = q.From ?? new DateOnly(today.Year, today.Month, 1);
        var last = q.To ?? today;
        if (first < new DateOnly(2017, 1, 1) || last > new DateOnly(2100, 12, 31) || first > last || last.DayNumber - first.DayNumber > 365)
            throw StaffFailure.Invalid("Tarih aralığı geçersiz. En fazla 366 gün seçin.");
        return (ToUtc(first), ToUtc(last.AddDays(1)));
        static DateTimeOffset ToUtc(DateOnly day) => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), Istanbul);
    }

    private static ReportDefinition Definition(StaffActor actor, string code)
    {
        var def = Definitions.FirstOrDefault(x => x.Code == code) ?? throw StaffFailure.Missing();
        if (!Allowed(actor, def)) throw StaffFailure.Denied();
        return def;
    }

    private static bool Allowed(StaffActor actor, ReportDefinition def) => actor.IsOwner ||
        !def.Financial && def.GroupName != "manager" && ReportSites(actor, def.GroupName).Length != 0;

    private static int[] ReportSites(StaffActor actor, string group)
    {
        if (actor.IsOwner) return actor.Profile.Locations.Select(x => x.Id).ToArray();
        string[] permissions = group switch
        {
            "stock" => [InventoryPermissions.InventoryRead],
            "transfer" => [TransferPermissions.Request, TransferPermissions.Warehouse, TransferPermissions.Review],
            "purchase" => [PurchasePermissions.Manage, PurchasePermissions.Receive, PurchasePermissions.Review],
            "supplier" => [PurchasePermissions.Manage],
            "sales" => [SalesPermissions.Sell, SalesPermissions.Checkout, SalesPermissions.Review],
            "employees" => [StaffPermissions.Employees],
            "review" => [StaffPermissions.Review],
            "history" => [StaffPermissions.History],
            _ => []
        };
        return permissions.SelectMany(p => NoticePolicy.Scope(actor, p)).Distinct().ToArray();
    }

    private static ReportRow Row(ReportDefinition def, ReportSample x, bool money) =>
        new(x.Id, x.At, x.Reference, x.Name, x.Sku, x.Location, x.Kind ?? Status(def, x.State), x.Quantity,
            x.Reserved, x.Available, money ? x.Gross : null, money ? x.Returned : null,
            money && (x.Gross.HasValue || x.Returned.HasValue) && def.GroupName == "sales" ? (x.Gross ?? 0) - (x.Returned ?? 0) : null);

    private static string? Status(ReportDefinition def, int state) => def.GroupName switch
    {
        "stock" when def.Code == "movements" => state switch
        {
            1 => "Açılış", 2 => "Düzeltme", 3 => "Karşı hareket", 4 => "Transfer çıkışı", 5 => "Transfer girişi",
            6 => "Transfer iadesi", 7 => "Mal kabul", 8 => "Kasa satışı", 9 => "Satış iadesi", 10 => "Hasarlı iade", _ => null
        },
        "stock" => state == 1 ? "Kritik" : "Normal",
        "transfer" => state switch
        {
            1 => "Taslak", 2 => "Onay Bekliyor", 3 => "Onaylandı", 4 => "Kısmen Onaylandı", 5 => "Reddedildi",
            6 => "Hazırlanıyor", 7 => "Kısmen Sevk Edildi", 8 => "Yolda", 9 => "Kısmen Teslim Alındı", 10 => "Tamamlandı",
            11 => "İptal Edildi", _ => null
        },
        "purchase" => state switch
        {
            1 => "Taslak", 2 => "Onay Bekliyor", 3 => "Onaylandı", 4 => "Reddedildi", 5 => "Sipariş Verildi",
            6 => "Kısmen Teslim Alındı", 7 => "Tamamlandı", 8 => "İptal Edildi", _ => null
        },
        "supplier" => state == 1 ? "Aktif" : "Pasif",
        "sales" when def.Code is "returns" or "return-trend" => state == 2 ? "Hasarlı" : "Satılabilir",
        "sales" => "Tamamlandı",
        _ => null
    };

    private sealed record ReportDefinition(string Code, string Title, string GroupName, bool Financial = false, string? Group = null)
    {
        internal ReportType ToContract() => new(Code, Title, Financial);
    }
}
