using System.Globalization;
using System.Text;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Operations;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Assistant;

internal sealed record RetailTopicDefinition(string Code, string Title, string Question, bool Snapshot, string[] Roles, string[] Permissions);

internal static class RetailTopics
{
    private const string Manager = "manager", Assistant = "assistant-manager", Department = "department-supervisor",
        Seller = "salesperson", Cashier = "cashier", Warehouse = "warehouse-supervisor", Buyer = "purchasing-officer";

    internal static readonly RetailTopicDefinition[] Catalog =
    [
        new("performance", "Yönetim özeti", "Mağaza performansını özetle.", false, [Manager], []),
        new("best", "En çok satanlar", "Bu ay en çok hangi ürünler satıldı?", false, [Manager, Assistant, Department, Seller], [SalesPermissions.Review, SalesPermissions.Sell]),
        new("slow", "Yavaş hareket edenler", "En az satılan ürünler hangileri?", false, [Manager, Assistant, Department], [SalesPermissions.Review]),
        new("mix", "Beden ve renk performansı", "Beden ve renk satışlarını karşılaştır.", false, [Manager, Assistant, Department], [SalesPermissions.Review]),
        new("sales", "Satış özeti", "Bu haftanın satışlarını özetle.", false, [Manager, Assistant, Department, Cashier], [SalesPermissions.Checkout, SalesPermissions.Review]),
        new("daily", "Günlük satış raporu", "Günlük satış raporunu göster.", false, [Manager], []),
        new("weekly", "Haftalık satış raporu", "Haftalık satış raporunu göster.", false, [Manager], []),
        new("monthly", "Aylık satış raporu", "Aylık satış raporunu göster.", false, [Manager], []),
        new("receipts", "Satış fişleri", "Satış fişlerini özetle.", false, [Manager, Cashier], [SalesPermissions.Checkout]),
        new("returns", "İade analizi", "Onaylanan iadeleri analiz et.", false, [Manager, Assistant, Cashier], [SalesPermissions.Checkout, SalesPermissions.Review]),
        new("profit", "Gelir ve kâr verisi", "Bu ayın gelirini ve kâr durumunu göster.", false, [Manager], []),
        new("review", "Personel başvuruları", "Bekleyen personel başvurularını özetle.", true, [Manager, Assistant], [StaffPermissions.Review]),
        new("stock", "Stok analizi", "Depomuzdaki stokları analiz et.", true, [Manager, Assistant, Department, Warehouse, Buyer], [InventoryPermissions.InventoryRead]),
        new("products", "Satışa uygun ürünler", "Bu reyondaki mevcut ürünleri ve renkleri göster.", true, [Seller], [InventoryPermissions.InventoryRead]),
        new("shortage", "Kritik stok", "Kritik stoktaki ürünleri göster.", true, [Manager, Assistant, Department, Warehouse, Buyer], [InventoryPermissions.InventoryRead]),
        new("overstock", "Yüksek stok sinyalleri", "Fazla stok biriken ürünleri göster.", true, [Manager, Warehouse, Buyer], [InventoryPermissions.InventoryRead]),
        new("replenish", "Tedarik önerileri", "Hangi ürünleri yeniden sipariş etmeliyiz?", true, [Manager, Department, Warehouse, Buyer], [InventoryPermissions.InventoryRead]),
        new("movements", "Stok hareketleri", "Stok hareketlerini analiz et.", false, [Manager, Assistant, Department, Warehouse], [InventoryPermissions.InventoryRead]),
        new("shipments", "Sevkiyat ve bekleyen talepler", "Sevkiyatları ve açık tedarik taleplerini özetle.", false, [Manager, Assistant, Department, Warehouse], [TransferPermissions.Request, TransferPermissions.Warehouse, TransferPermissions.Review]),
        new("reservations", "Stok rezervasyonları", "Rezerve stokları göster.", true, [Manager, Warehouse], [InventoryPermissions.InventoryRead]),
        new("purchase", "Satın alma siparişleri", "Satın alma siparişlerini analiz et.", false, [Manager, Assistant, Buyer, Warehouse], [PurchasePermissions.Manage, PurchasePermissions.Review, PurchasePermissions.Receive]),
        new("supplier", "Tedarikçi maliyetleri", "Tedarikçi maliyetlerini aynı SKU için karşılaştır.", false, [Manager, Buyer], [PurchasePermissions.Manage]),
        new("demand", "Talep tahmini", "Depo çıkışlarına göre talebi tahmin et.", false, [Manager, Buyer], [PurchasePermissions.Manage]),
        new("guide", "Beden rehberi", "Müşteriye uygun beden öner.", true, [Seller, Manager], []),
        new("help", "Kullanım yardımı", "Bu çalışma alanını nasıl kullanırım?", true, [], [])
    ];

    internal static WorkLocation[] Locations(StaffActor actor, RetailTopicDefinition topic)
    {
        if (!topic.Roles.Contains(actor.Profile.Role.Code)) return [];
        if (topic.Code == "guide" && actor.IsOwner) return actor.Profile.Locations;
        if (topic.Code is "guide" or "products") return AssistantRegistry.SizeGuideLocations(actor);
        var locations = actor.Profile.Locations;
        if (actor.IsOwner && topic.Code is not ("supplier" or "demand")) return locations;
        if (topic.Code is "supplier" or "demand") locations = locations.Where(l => l.Kind == 1).ToArray();
        if (actor.IsOwner) return locations;
        // The Phase 16 department view authorizes aggregates for the assigned department only.
        // Itemized sales, receipt references, and monetary fields are still restricted by the existing sales permissions.
        if (actor.Profile.Role.Code == Department && topic.Code is "best" or "slow" or "mix" or "sales")
        {
            var inventory = NoticePolicy.Scope(actor, InventoryPermissions.InventoryRead);
            var department = NoticePolicy.Scope(actor, TransferPermissions.Request);
            return locations.Where(l => l.Kind == 2 && inventory.Contains(l.Id) && department.Contains(l.Id)).ToArray();
        }

        var permittedSites = topic.Permissions.SelectMany(p => NoticePolicy.Scope(actor, p)).ToHashSet();
        return locations.Where(l => permittedSites.Contains(l.Id)).ToArray();
    }

    // Only canonical dictionary entries may leave the server. Never pass names, IDs or raw phrases.
    private static readonly string[] Concepts = ["müşteri", "beden", "öner", "kazanç", "gelir", "depo", "reyon",
        "adet", "ürün", "talep", "gören", "görmeyen", "tüken", "eksil", "satıl", "satış", "yavaş", "hızlı",
        "hareketsiz", "çok", "az", "popüler", "satan", "iade", "sevkiyat", "kasa", "fiş", "tedarik", "maliyet",
        "sipariş", "stok", "raf", "yenile", "alım", "kârlılık", "düşük", "kalan", "bekleyen", "başvuru", "durgun",
        "sürüm", "bulunur", "sat", "satanlar", "tercih", "edilen", "ciro", "tekrar", "gerek", "hareket"];
    internal static string[] Signals(string? question) => Normalize(question).Split([' ', ',', '?', '.', '\n', '\r'],
        StringSplitOptions.RemoveEmptyEntries).Select(word => Concepts.Where(concept => word.StartsWith(concept, StringComparison.Ordinal))
            .MaxBy(concept => concept.Length)).OfType<string>().Take(18).ToArray();

    internal static RetailTopicDefinition? Match(string? question)
    {
        var q = string.Join(" ", Normalize(question).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (q.Length == 0) return null;
        var exact = Catalog.FirstOrDefault(t => Normalize(t.Question) == q);
        if (exact is not null) return exact;
        var code = q switch
        {
            _ when FitConversation.Garment(q)!=null && (q.Contains("kaldı") || q.Contains("var mı") ||
                q.Contains("kaç") && q.Contains("var") || q.Contains("stokta") && q.Contains("beden")) => "products",
            _ when FitConversation.IsFit(q) => "guide",
            _ when q.Contains("beden") && (q.Contains("renk") || q.Contains("performans")) => "mix",
            _ when q.Contains("beden") && (q.Contains("öner") || q.Contains("müşteri")) => "guide",
            _ when q.Contains("eksik") || q.Contains("tüken") || q.Contains("azalan stok") || q.Contains("stok açığ") => "shortage",
            _ when q.Contains("yeniden sipariş") || q.Contains("tekrar sipariş") || q.Contains("sipariş ver") => "replenish",
            _ when q.Contains("sat") && (q.Contains("çok sat") || q.Contains("en çok") || q.Contains("en fazla") || q.Contains("en iyi")) || q.Contains("en popüler ürün") => "best",
            _ when q.Contains("en az") && q.Contains("sat") || q.Contains("yavaş") || q.Contains("yavas") ||
                q.Contains("satılmayan") || q.Contains("az satan") || q.Contains("hareketsiz") || q.Contains("elde kalan") ||
                q.Contains("hareket") && (q.Contains("yav") || q.Contains("yva")) => "slow",
            _ when q.Contains("kâr") || q.Contains("kar marj") || (q.Contains("gelir") && !q.Contains("uygun gelir") && (q.Contains("satış") || q.Contains("toplam") || q.Contains("rapor") || q.Contains("gelirimiz") || q.Contains("mağaza"))) || q.Contains("ciro") => "profit",
            _ when q.Contains("iade") => "returns",
            _ when q.Contains("fiş") => "receipts",
            _ when q.Contains("tahmin") => "demand",
            _ when q.Contains("tedarikçi") || q.Contains("maliyet") => "supplier",
            _ when q.Contains("yeniden sipariş") || q.Contains("tedarik öner") || q.Contains("sipariş etmel") => "replenish",
            _ when q.Contains("satın alma") => "purchase",
            _ when q.Contains("başvuru") || q.Contains("personel onay") => "review",
            _ when q.Contains("sevkiyat") || q.Contains("stok taleb") => "shipments",
            _ when q.Contains("rezerv") => "reservations",
            _ when q.Contains("hareket") => "movements",
            _ when q.Contains("fazla stok") || q.Contains("yüksek stok") => "overstock",
            _ when q.Contains("kritik stok") || q.Contains("eksik stok") => "shortage",
            _ when q.Contains("stok") => "stock",
            _ when q.Contains("satış") || q.Contains("satıldı") => "sales",
            _ when q.Contains("mevcut ürün") || q.Contains("renk") || q.Contains("satışa uygun ürün") => "products",
            _ when q.Contains("performans") => "performance",
            _ when q.Contains("nasıl") || q.Contains("yardım") => "help",
            _ => ""
        };
        return Catalog.FirstOrDefault(t => t.Code == code);
    }

    internal static string Normalize(string? value) => (value ?? "").Normalize(NormalizationForm.FormC)
        .Trim().TrimEnd('?', '.', '!').ToLower(CultureInfo.GetCultureInfo("tr-TR"));
}
