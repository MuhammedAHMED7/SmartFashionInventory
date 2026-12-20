using System.Drawing.Imaging;
using System.Net.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Api.Inventory;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    private sealed class ShowcaseFactAttribute : InteractiveWinFormsFactAttribute
    {
        public ShowcaseFactAttribute()
        {
            if (new[] { DemoOwner, DemoRuntime, "SFI_SHOWCASE_DATABASE" }
                .Any(key => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(key))))
                Skip = "Requires the dedicated university fixture.";
        }
    }

    private sealed class ShowcaseClock(DateTimeOffset start) : TimeProvider
    {
        private long _seconds;
        public override DateTimeOffset GetUtcNow() => start.AddSeconds(Interlocked.Increment(ref _seconds));
    }

    private static InventoryDbContext ShowcaseDatabase(out string runtime)
    {
        var owner = DemoConnection(DemoOwner, "sfi_v3_migrator");
        var user = DemoConnection(DemoRuntime, "sfi_v3_runtime");
        Assert.Equal(owner.Database, user.Database);
        Assert.Equal(owner.Port, user.Port);
        Assert.Equal(Environment.GetEnvironmentVariable("SFI_SHOWCASE_DATABASE"), owner.Database);
        runtime = user.ConnectionString;
        var config = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(config, owner.ConnectionString);
        return new InventoryDbContext(config.Options);
    }

    private static bool Fashion => Environment.GetEnvironmentVariable("SFI_FASHION_FIXTURE") == "1";

    private static async Task OpenCollectionAsync(InventoryDbContext db, DateTimeOffset start)
    {
        Assert.False(await db.Products.AnyAsync() || await db.Set<User>().AnyAsync() ||
            await db.Set<InventoryLocation>().AnyAsync() || await db.Set<StoreSettings>().AnyAsync());
        await using var tx = await db.Database.BeginTransactionAsync();
        if (Fashion)
            await db.Database.ExecuteSqlRawAsync("""
                DO $block$ DECLARE seq record;
                BEGIN
                  FOR seq IN SELECT sequencename FROM pg_sequences WHERE schemaname='sfi_v3'
                    AND sequencename NOT LIKE 'InventoryLocations%' AND sequencename NOT LIKE 'Categories%'
                    AND sequencename NOT LIKE 'Departments%'
                  LOOP EXECUTE format('ALTER SEQUENCE sfi_v3.%I RESTART WITH 10001',seq.sequencename); END LOOP;
                END $block$;
                """);
        var settings = new StoreSettings();
        settings.Update(Fashion ? "Fashion · Akademik" : "Atölye Moda · Demo", null, null, null, null, false);
        db.Add(settings);
        var depot = new InventoryLocation { Code = "MERKEZ", Name = "Merkez Depo", Kind = LocationKind.Warehouse };
        string[] types = ["Gömlek", "Tişört", "Pantolon", "Ceket", "Elbise", "Bluz", "Pantolon", "Etek",
            "Tişört", "Pantolon", "Takım", "Mont", "Ayakkabı", "Ayakkabı", "Ayakkabı"];
        string[] colors = ["Lacivert", "Bordo", "Bej", "Siyah", "Bordo", "Krem", "Siyah", "Lacivert",
            "Bej", "Lacivert", "Bordo", "Siyah", "Siyah", "Bej", "Lacivert"];
        var values = (await db.Set<CatalogValue>().ToListAsync()).ToDictionary(x => (x.Kind, x.NameKey));
        CatalogValue Option(CatalogKind kind, string name)
        {
            if (!values.TryGetValue((kind, CatalogText.Key(name)), out var v)) values[(kind, CatalogText.Key(name))] = v = new CatalogValue(kind, name);
            return v;
        }
        var photos = new List<(Product Product, byte[] Image)>();
        using var stream = typeof(StaffWinFormsTests).Assembly.GetManifestResourceStream("Showcase.png")!;
        using var sheet = new Bitmap(stream);
        foreach (var (dept, code, label) in new[] { (0, "E", "Erkek"), (1, "K", "Kadın"), (2, "C", "Çocuk") })
        {
            var category = new Category { Name = label, NameKey = CatalogText.Key(label) };
            var rack = new InventoryLocation { Code = code + "-REYON", Name = label + " Reyonu", Kind = LocationKind.Department,
                Department = new Department { Code = code, Name = label } };
            using var catalog = Fashion ? typeof(StaffWinFormsTests).Assembly.GetManifestResourceStream($"Fashion{code}.png") : null;
            using var fabric = catalog is null ? null : new Bitmap(catalog);
            if (Fashion)
            {
                types = ["Tişört","Tişört","Gömlek","Gömlek","Pantolon","Pantolon","Kazak","Kazak","Ceket","Ceket","Mont","Mont"];
                colors = ["Lacivert","Siyah","Siyah","Bordo","Bej","Bej","Lacivert","Lacivert","Siyah","Bordo","Bordo","Bej"];
            }
            for (var line = 0; line < (Fashion ? 12 : 5); line++)
            {
                var index = Fashion ? line : line == 4 ? 12 + dept : dept * 4 + line;
                var source = fabric ?? sheet;
                var width = source.Width / 4;
                var height = source.Height / (Fashion ? 3 : 4);
                using var photo = source.Clone(new Rectangle(index % 4 * width, index / 4 * height, width, height), PixelFormat.Format24bppRgb);
                using var output = new MemoryStream();
                photo.Save(output, ImageFormat.Png);
                var bytes = CatalogPng.Clean(output.ToArray());
                for (var style = 0; style < (Fashion ? 1 : 4); style++)
                for (var fit = 0; fit < (Fashion ? 4 : 3); fit++)
                {
                    string[] brands = ["Atlas", "Kuzey", "Vadi", "İpek"];
                    string[] series = ["Pera", "Boğaz", "Ada", "Ege"];
                    string[] sizes = line == 4 ? dept switch { 0 => ["41","42","43"], 1 => ["37","38","39"], _ => ["30","31","32"] } :
                        dept == 2 ? ["6-7", "8-9", "10-11"] : ["S", "M", "L"];
                    if (Fashion) sizes = ["S","M","L","XL"];
                    var name = $"{label} {series[style]} {types[index]}";
                    var serial = (Fashion ? "AKD-" : "") + $"{code}-{line + 1:00}-{style + 1:00}";
                    if (Fashion) name = $"{label} Akademi {types[index]} {line + 1:00}";
                    var p = new Product
                    {
                        Name = name, NameKey = CatalogText.Key(name), Sku = $"{serial}-{fit + 1}", StyleCode = serial,
                        Category = category, ProductType = types[index], Brand = brands[style], Color = colors[index], Size = sizes[fit],
                        BrandOption = Option(CatalogKind.Brand, brands[style]), ColorOption = Option(CatalogKind.Color, colors[index]),
                        SizeOption = Option(CatalogKind.Size, sizes[fit]), CreatedAt = start,
                        PurchasePriceKurus = 12500 + line * 3500, SalePriceKurus = 39900 + line * 8000 + style * 4000,
                        Description = "Akademik koleksiyon · örnek ürün görseli"
                    };
                    foreach (var site in new[] { depot, rack })
                    {
                        var stock = new InventoryStock(p, site, site == depot ? ((Fashion ? line % 2 == 0 && fit == 3 : style == 3 && fit == 2) ? 3 : 20) :
                            (Fashion ? line % 2 == 0 && fit == 3 : fit == 2 && style == 3) ? 2 : 18, 4);
                        db.Stocks.Add(stock);
                        db.Movements.Add(new StockMovement(stock, $"showcase:{p.Sku}:{site.Code}", start));
                    }
                    photos.Add((p, bytes));
                }
            }
        }
        await db.SaveChangesAsync();
        foreach (var pair in photos)
        {
            var image = new ProductImage { ProductId = pair.Product.Id };
            image.Replace(pair.Image);
            db.Add(image);
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        db.ChangeTracker.Clear();
    }

    [ShowcaseFact, Trait("Area", "Showcase")]
    public async Task PrepareUniversityStore()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var now = DateTimeOffset.UtcNow.AddHours(-1);
        if (!await db.AuditLogs.AnyAsync(x => x.Action == "showcase-complete"))
        {
            await OpenCollectionAsync(db, now.AddDays(-82));
            var sites = await db.Set<InventoryLocation>().Where(s => s.Kind == LocationKind.Department).OrderBy(s => s.Code).ToArrayAsync();
            var depot = await db.Set<InventoryLocation>().SingleAsync(x => x.Kind == LocationKind.Warehouse);
            var suppliers = new List<int>();
            for (var period = 0; period < 10; period++)
            {
                var date = now.AddDays(Fashion ? new[] { -81,-63,-51,-38,-26,-15,-8,-5,-2,0 }[period] : -81 + period * 9);
                var clock = new ShowcaseClock(date);
                await using var api = await TestApi.StartAsync("Development", runtime, clock, settings: ["--Gemini:ApiKey="]);
                var clients = DemoUsers.Select(_ => api.CreateClient()).ToArray();
                try
                {
                    var team = clients.Select(http => new StaffApiClient(http, clock: clock)).ToArray();
                    var manager = team[0];
                    if (period == 0)
                    {
                        using var scope = api.Services.CreateScope();
                        await scope.ServiceProvider.GetRequiredService<StaffIdentity>().BootstrapAsync(
                            "Deniz Kaya", DemoUsers[0], Credential(0), Credential(0), default);
                    }
                    await manager.SignInAsync(true, new(DemoUsers[0], Credential(0)));
                    if (period == 0)
                    {
                        string[] names = ["Deniz Kaya", "Ece Deniz", "Arda Güneş", "Lale Ekin", "Mert Yıldız", "Bora Aslan", "Eylül Aras"];
                        for (var i = 1; i < 7; i++)
                        {
                            var ids = i >= 5 ? new[] { depot.Id } : sites.Select(s => s.Id).ToArray();
                            await team[i].RegisterAsync(new(names[i], DemoUsers[i], null, i + 1, ids[0], Credential(i), Credential(i)));
                            var request = (await manager.GetAsync<StaffRequest[]>("/staff/requests")).Single(x => x.Username == DemoUsers[i]);
                            await manager.SendAsync(HttpMethod.Post, $"/staff/requests/{request.Id}/decision",
                                new DecideAccount(true, i + 1, ids, "Sunum ekibi"));
                        }
                    }
                    for (var i = 1; i < 7; i++)
                        await team[i].SignInAsync(false, new(DemoUsers[i], Credential(i)));
                    var section = team[2];
                    var seller = team[3];
                    var cashier = team[4];
                    var warehouse = team[5];
                    var buyer = team[6];
                    if (period == 0)
                    {
                        foreach (var title in new[] { "Ada Giyim", "Yaka Dokuma", "Beyaz Keten", "Kıyı Tekstil", "Gün İplik", "Çınar Deri", "Mavi Kumaş", "Ova Triko" })
                        {
                            var supplier = await buyer.PostAsync<SupplierDetail>("/suppliers",
                                new SaveSupplier(null, $"TED-{suppliers.Count + 1:00}", title, null, null, null, null, null, null, null, true));
                            suppliers.Add(supplier.Supplier.Id);
                        }
                    }
                    var site = sites[period % sites.Length];
                    var products = await db.Stocks.Where(s => s.LocationId == site.Id && s.OnHand > 4)
                        .OrderBy(s => s.Product.Sku).Select(s => s.ProductId).ToArrayAsync();
                    for (var j = 0; j < (period % 2 == 0 ? 2 : 1); j++)
                    {
                        var n = period * 2 + j;
                        var product = products[n];
                        var po = await Purchase(buyer, "/purchase-orders", new SavePurchaseOrder(null, suppliers[n % 8], depot.Id,
                            DateOnly.FromDateTime(date.UtcDateTime), null, "Sezon siparişi", [new(product, 8, 12500 + j * 500)]));
                        var path = $"/purchase-orders/{po.Id}";
                        po = await Purchase(buyer, path + "/submit", new PurchaseOrderCommand(po.Version));
                        if (period == 9) continue;
                        if (period == 8 && j == 1)
                        {
                            await Purchase(manager, path + "/reject", new PurchaseOrderCommand(po.Version, "Alternatif teklif bekleniyor"));
                            continue;
                        }
                        po = await Purchase(manager, path + "/approve", new PurchaseOrderCommand(po.Version));
                        po = await Purchase(buyer, path + "/order", new PurchaseOrderCommand(po.Version));
                        if (Fashion && j == 1 && period > 0) continue;
                        await Purchase(warehouse, path + "/receipts", new PurchaseOrderCommand(po.Version, Document: $"MAL-{n:000}",
                            Lines: [new(product, period == 8 ? 4 : 8)]));
                    }
                    for (var j = 0; j < (Fashion ? 3 : 2); j++)
                    {
                        var product = products[period * 2 + j];
                        var request = await Transfer(section, "/stock-requests", new OpenStockRequest(depot.Id, site.Id,
                            "Reyon takviyesi", [new(product, 3)]));
                        var path = $"/stock-requests/{request.Id}";
                        request = await Transfer(section, path + "/submit", new StockRequestCommand(request.Version));
                        if (j == 2 && period % 2 == 0) continue;
                        request = await Transfer(warehouse, path + "/decision", new StockRequestCommand(request.Version, Lines: [new(product, 3)]));
                        if (j == 2) continue;
                        request = await Transfer(warehouse, path + "/prepare", new StockRequestCommand(request.Version));
                        request = await Transfer(warehouse, path + "/shipments", new StockRequestCommand(request.Version,
                            Reference: $"SEVK-{period}-{j}", Lines: [new(product, 3)]));
                        var batch = Assert.Single((await warehouse.GetAsync<StockRequestDetail>(path)).Batches);
                        await Transfer(section, path + "/receipts", new StockRequestCommand(request.Version,
                            Reference: $"TESLIM-{period}-{j}", ShipmentId: batch.Id, Lines: [new(product, period == 9 && j == 1 ? 2 : 3)]));
                    }
                    for (var j = 0; j < (period == 9 ? 20 : 10); j++)
                    {
                        var item = products[(period * 5 + j * 3) % products.Length];
                        var sale = await Sale(seller, "/sales/requests", new SaveSaleRequest(null, site.Id, [new(item, 1 + j % 2)]));
                        var path = $"/sales/requests/{sale.RequestId}";
                        sale = await Sale(seller, path + "/send", new SaleCommand(sale.Version));
                        if (j >= 10) continue;
                        sale = await Sale(cashier, path + "/confirm", new SaleCommand(sale.Version));
                        Assert.Equal(SaleStatus.Completed, sale.Status);
                        if (j >= (Fashion ? 3 : 1)) continue;
                        var slip = await cashier.GetAsync<SaleReceipt>($"/sales/{sale.SaleId}/receipt");
                        var refund = await Sale(cashier, $"/sales/{sale.SaleId}/returns", new OpenSaleReturn(
                            [new ReturnLineInput(slip.Items[0].Id, 1, ReturnCondition.Sellable)], "Beden değişikliği"));
                        if (period == 9) continue;
                        var decision = period == 8 ? "reject" : "approve";
                        await Sale(manager, $"/sales/returns/{refund.ReturnId}/{decision}", new SaleCommand(refund.Version,
                            period == 8 ? "Ürün kullanılmış" : "İade koşullarına uygun"));
                    }
                    if (period == 9)
                    {
                        foreach (var (username, name) in new[] { ("Demo.Aday", "Selin Ada"), ("Demo.Basvuru", "Efe Bulut") })
                        {
                            var password = NewFixturePassword();
                            await section.RegisterAsync(new(name, username, null, 4, site.Id, password, password));
                        }
                        if (Fashion)
                            foreach (var label in new[] { "Bir", "İki", "Üç", "Dört" })
                            {
                                var pass = NewFixturePassword();
                                await section.RegisterAsync(new("Akademi Aday " + label, "Demo.Aday" + label.Length + (int)label[0], null, 4, site.Id, pass, pass));
                            }
                        var row = (await manager.GetAsync<StaffRequest[]>("/staff/requests")).Single(x => x.Username == "Demo.Basvuru");
                        await manager.SendAsync(HttpMethod.Post, $"/staff/requests/{row.Id}/decision",
                            new DecideAccount(false, null, null, "Açık pozisyon bulunmuyor"));
                    }
                    foreach (var client in team) await client.SignOutAsync();
                }
                finally
                {
                    foreach (var client in clients) client.Dispose();
                    await api.StopAsync();
                }
            }
            db.AuditLogs.Add(new AuditLog { Action = "showcase-complete", Reference = "academic-collection-v1", OccurredAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await ReconcileAsync(db);
        Console.WriteLine(Fashion ? "Fashion verified: 36 styles, 144 SKUs" : "Showcase verified: 60 styles, 180 SKUs, 100 sales, 10 queued, 10 returns, 15 orders, 20 transfers.");
    }

    private static async Task ReconcileAsync(InventoryDbContext db)
    {
        Assert.Equal(Fashion ? 36 : 60, await db.Products.Select(x => x.StyleCode).Distinct().CountAsync());
        Assert.Equal(Fashion ? 144 : 180, await db.Products.CountAsync());
        Assert.Equal(Fashion ? 144 : 180, await db.Set<ProductImage>().CountAsync());
        Assert.Equal(8, await db.Set<Supplier>().CountAsync());
        Assert.Equal(15, await db.Set<PurchaseOrder>().CountAsync());
        Assert.Equal(20, await db.Set<StockTransfer>().CountAsync(x => x.Kind == StockWorkflowAction.Ship));
        Assert.Equal(Fashion ? 30 : 10, await db.Set<SaleRefund>().CountAsync());
        Assert.Equal(100, await db.Set<RegisterSale>().CountAsync());
        Assert.Equal(100, await db.Set<SaleSlip>().CountAsync());
        Assert.Equal(10, await db.Set<SaleOrder>().CountAsync(x => x.Status == CheckoutState.Queued));
        Assert.False(await db.Set<RegisterSale>().AnyAsync(s => s.GrossKurus != s.Lines.Sum(l => l.Quantity * l.UnitKurus)));
        Assert.False(await db.Set<RegisterSaleLine>().AnyAsync(l => l.Movement.Delta != -l.Quantity));
        Assert.False(await db.Set<PurchaseReceiptLine>().AnyAsync(l => l.Movement.Delta != l.Quantity));
        Assert.False(await db.Set<SaleRefundLine>().AnyAsync(l => l.Movement != null && l.Movement.Delta != l.Quantity));
        var movements = (await db.Movements.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync()).ToLookup(x => (x.ProductId, x.LocationId));
        foreach (var stock in await db.Stocks.AsNoTracking().ToListAsync())
        {
            var balance = 0;
            foreach (var step in movements[(stock.ProductId, stock.LocationId)])
            {
                Assert.Equal(balance, step.Before);
                balance += step.Delta;
                Assert.Equal(balance, step.After);
            }
            Assert.Equal(balance, stock.OnHand);
            Assert.InRange(stock.Reserved, 0, stock.OnHand);
        }
    }
}
