using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Inventory;

internal sealed partial class CatalogService(InventoryDbContext db, StaffIdentity identity, TimeProvider clock)
{
    private DateTimeOffset Now => clock.GetUtcNow();

    internal async Task<CatalogOptions> OptionsAsync(string hash, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var scope = actor.Profile.Permissions.Where(p => p is InventoryPermissions.CatalogRead or InventoryPermissions.InventoryRead)
            .SelectMany(actor.Scope).Distinct().ToHashSet();
        if (!actor.Profile.Permissions.Contains(InventoryPermissions.CatalogRead) && !actor.Profile.Permissions.Contains(InventoryPermissions.InventoryRead))
            throw StaffFailure.Denied();

        var categories = await db.Set<Category>().AsNoTracking().OrderBy(c => c.NameKey)
            .Select(c => new CatalogChoice(c.Id, "category", c.Name, c.IsActive)).ToArrayAsync(stop);
        var choices = await db.Set<CatalogValue>().AsNoTracking().OrderBy(c => c.NameKey).ToArrayAsync(stop);
        CatalogChoice[] Of(CatalogKind kind) => choices.Where(c => c.Kind == kind)
            .Select(c => new CatalogChoice(c.Id, KindText(kind), c.Name, c.IsActive)).ToArray();
        return new CatalogOptions(categories, Of(CatalogKind.Brand), Of(CatalogKind.Size), Of(CatalogKind.Color),
            actor.Profile.Locations.Where(l => scope.Contains(l.Id)).ToArray());
    }

    internal async Task<CategorySummary[]> CategoriesAsync(string hash, int? locationId, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var scoped = Products(actor, locationId);
        var counts = await scoped.GroupBy(x => x.CategoryId)
            .Select(g => new { Id = g.Key, Models = g.Select(x => x.StyleCode).Distinct().Count() }).ToArrayAsync(stop);
        var types = await scoped.Select(x => new { x.CategoryId, x.ProductType }).Distinct().OrderBy(x => x.ProductType).ToArrayAsync(stop);
        var byCategory = types.ToLookup(t => t.CategoryId, t => t.ProductType);
        return counts.Select(x => new CategorySummary(x.Id, x.Models, byCategory[x.Id].ToArray())).ToArray();
    }

    internal async Task<PageResult<CatalogProduct>> ProductsAsync(string hash, InventoryQuery input, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var products = FilterProducts(Products(actor, input.LocationId), input);
        if (input.Low is bool low)
        {
            var sites = LocationScope(actor, InventoryPermissions.CatalogRead, input.LocationId);
            products = products.Where(p => db.Stocks.Any(s => s.ProductId == p.Id && sites.Contains(s.LocationId) &&
                (s.OnHand - s.Reserved <= s.LowStockThreshold) == low));
        }

        if (input.ByStyle == true)
        {
            // Choose one authorized SKU per model before counting, sorting and paging cards.
            var idsByStyle = products.GroupBy(p => p.StyleCode).Select(g =>
                g.Min(p => p.IsActive ? (int?)p.Id : null) ?? g.Min(p => p.Id));
            products = products.Where(p => idsByStyle.Contains(p.Id));
        }
        // Showcase one available catalog entry per type before listing the other sizes.
        // Apply exactly the same site/role and search filters to the representatives.
        var representatives = products.Where(p => p.IsActive).GroupBy(p => p.ProductType).Select(g => g.Min(p => p.Id));
        var ordered = input.Sort switch
        {
            "collection" => products.OrderByDescending(p => representatives.Contains(p.Id)).ThenBy(p => p.Id),
            "price" => Sort(products, p => p.SalePriceKurus, input.Desc == true),
            "sku" => Sort(products, p => p.Sku, input.Desc == true),
            "updated" => Sort(products, p => p.UpdatedAt ?? p.CreatedAt, input.Desc == true),
            _ => Sort(products, p => p.NameKey, input.Desc == true)
        };
        var page = await PageAsync(Project(ordered.ThenBy(p => p.Id)), input, stop);
        if (page.Items.Length == 0 || !actor.Profile.Permissions.Contains(InventoryPermissions.InventoryRead)) return page;
        var visible = actor.Scope(InventoryPermissions.InventoryRead)
            .Intersect(LocationScope(actor, InventoryPermissions.CatalogRead, input.LocationId)).ToArray();
        var ids = page.Items.Select(p => p.Id).ToArray();
        var balances = await db.Stocks.AsNoTracking().Where(s => visible.Contains(s.LocationId) && ids.Contains(s.ProductId))
            .GroupBy(s => s.ProductId).Select(g => new
            {
                Id = g.Key, Quantity = g.Sum(s => s.OnHand - s.Reserved),
                Low = g.Any(s => s.OnHand - s.Reserved <= s.LowStockThreshold),
                Sites = g.Count(), Name = g.Min(s => s.Location.Name)
            }).ToDictionaryAsync(x => x.Id, stop);
        return page with { Items = page.Items.Select(p => balances.TryGetValue(p.Id, out var b)
            ? p with { AvailableAtLocation = b.Quantity, Location = b.Sites == 1 ? b.Name : $"{b.Sites} konum", LowStock = b.Low }
            : p).ToArray() };
    }

    private static IQueryable<Product> FilterProducts(IQueryable<Product> products, InventoryQuery input)
    {
        if (input.MinKurus < 0 || input.MaxKurus < 0 || input.MinKurus > input.MaxKurus || input.ProductType?.Length > 100 || input.StyleCode?.Length > 100)
            throw StaffFailure.Invalid("Fiyat aralığını ve alt kategoriyi kontrol edin.");
        if (input.MinKurus is long min) products = products.Where(p => p.SalePriceKurus >= min);
        if (input.MaxKurus is long max) products = products.Where(p => p.SalePriceKurus <= max);
        if (input.StyleCode is { Length: > 0 } style) products = products.Where(p => p.StyleCode == style);
        if (input.ProductType is { Length: > 0 } type) products = products.Where(p => p.ProductType == type);
        var term = SearchTerm(input.Q);
        var codeTerm = (input.Q?.Trim() ?? "").ToUpperInvariant();
        if (term != "") products = products.Where(p => p.NameKey.Contains(term) || p.Sku.Contains(codeTerm) ||
            p.StyleCode.Contains(codeTerm) || p.Barcode != null && p.Barcode.Contains(codeTerm) ||
            p.BrandOption != null && p.BrandOption.NameKey.Contains(term));
        if (input.ProductId is int id) products = products.Where(p => p.Id == id);
        if (input.CategoryId is int category) products = products.Where(p => p.CategoryId == category);
        if (input.BrandId is int brand) products = products.Where(p => p.BrandOptionId == brand);
        if (input.SizeId is int size) products = products.Where(p => p.SizeOptionId == size);
        if (input.ColorId is int color) products = products.Where(p => p.ColorOptionId == color);
        if (input.Active is bool active) products = products.Where(p => p.IsActive == active);
        return products;
    }

    internal async Task<CatalogProduct> ProductAsync(string hash, int id, int? locationId, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        return await ProductReadAsync(actor, id, locationId, stop);
    }

    private async Task<CatalogProduct> ProductReadAsync(StaffActor actor, int id, int? location, CancellationToken stop) =>
        await Project(Products(actor, location).Where(p => p.Id == id)).SingleOrDefaultAsync(stop) ?? throw StaffFailure.Missing();

    private IQueryable<CatalogProduct> Project(IQueryable<Product> query) => query.Select(p =>
        new CatalogProduct(p.Id, p.StyleCode, p.Sku, p.Name, p.Barcode, p.CategoryId, p.Category.Name,
            p.BrandOptionId, p.BrandOption == null ? p.Brand : p.BrandOption.Name, p.ProductType,
            p.SizeOptionId, p.SizeOption == null ? p.Size : p.SizeOption.Name,
            p.ColorOptionId, p.ColorOption == null ? p.Color : p.ColorOption.Name, p.Description,
            p.SalePriceKurus, p.IsActive, db.Set<ProductImage>().Any(i => i.ProductId == p.Id), p.CreatedAt, p.UpdatedAt, p.Version,
            null, null, null));

    private IQueryable<Product> Products(StaffActor actor, int? location)
    {
        var sites = LocationScope(actor, InventoryPermissions.CatalogRead, location);
        var products = db.Products.AsNoTracking();
        return actor.IsOwner && location is null ? products
            : products.Where(p => db.Stocks.Any(s => s.ProductId == p.Id && sites.Contains(s.LocationId)));
    }

    internal async Task<CatalogProduct> SaveProductAsync(string hash, int? id, SaveCatalogProduct input, CancellationToken stop) =>
        await WriteAsync(hash, async actor =>
        {
            actor.DemandOwner();
            actor.Scope(InventoryPermissions.ManageCatalog);
            var sku = Code(input.Sku);
            var style = Code(input.StyleCode);
            var name = Required(input.Name, 160);
            var type = Required(input.ProductType, 80);
            var notes = Optional(input.Description, 1000);
            var barcode = Optional(input.Barcode, 32)?.ToUpperInvariant();
            if (barcode is not null && (!AsciiCode(barcode) || barcode.Length < 4))
                throw StaffFailure.Invalid("Barkod biçimi geçersiz.");
            if (input.SalePriceKurus is < 0 or > 100_000_000_000)
                throw StaffFailure.Invalid("Satış fiyatı geçerli bir kuruş tutarı olmalıdır.");

            var product = id is int key ? await FindProductAsync(key, stop) : null;
            if (product is not null && product.Version != input.ExpectedVersion)
                throw Stale();
            if (product is null && input.ExpectedVersion.HasValue)
                throw StaffFailure.Invalid("Yeni ürün için sürüm gönderilemez.");
            if (product is not null && sku != product.Sku && (await db.Movements.AnyAsync(m => m.ProductId == product.Id, stop)
                || await db.Set<InventoryAdjustment>().AnyAsync(a => a.ProductId == product.Id, stop)))
                throw StaffFailure.Conflict("Geçmişi olan ürünün SKU değeri değiştirilemez.");

            var category = await db.Set<Category>().FindAsync([input.CategoryId], stop);
            if (category is null || (!category.IsActive && product?.CategoryId != input.CategoryId))
                throw StaffFailure.Invalid("Geçerli kategori seçin.");
            var brand = await ChoiceAsync(input.BrandId, CatalogKind.Brand, product?.BrandOptionId, stop);
            var size = await ChoiceAsync(input.SizeId, CatalogKind.Size, product?.SizeOptionId, stop);
            var color = await ChoiceAsync(input.ColorId, CatalogKind.Color, product?.ColorOptionId, stop);

            if (product is null)
            {
                product = new Product { Sku = sku, Name = name, Size = size.Name, Color = color.Name, Brand = brand.Name, CreatedAt = Now };
                db.Products.Add(product);
            }
            product.Sku = sku;
            product.StyleCode = style;
            product.Name = name;
            product.NameKey = CatalogText.Key(name);
            product.Barcode = barcode;
            product.CategoryId = category.Id;
            product.BrandOptionId = brand.Id;
            product.SizeOptionId = size.Id;
            product.ColorOptionId = color.Id;
            (product.Brand, product.Size, product.Color) = (brand.Name, size.Name, color.Name);
            product.ProductType = type;
            product.Description = notes;
            if (input.PurchasePriceKurus is < 0 or > 100_000_000_000)
                throw StaffFailure.Invalid("Alış fiyatı geçersiz.");
            if (input.PurchasePriceKurus is long cost) product.PurchasePriceKurus = cost;
            product.SalePriceKurus = input.SalePriceKurus;
            product.UpdatedAt = Now;
            await db.SaveChangesAsync(stop);
            if (input.Image != null)
            {
                var photo = await db.Set<ProductImage>().FindAsync([product.Id], stop);
                if (photo == null) db.Add(photo = new ProductImage { ProductId = product.Id });
                photo.Replace(CatalogPng.Clean(input.Image));
                await db.SaveChangesAsync(stop);
                Audit("catalog-image-saved", actor, $"catalog:product:{product.Id}");
            }
            Audit(id.HasValue ? "catalog-product-edited" : "catalog-product-created", actor, $"catalog:product:{product.Id}");
            return await ProductReadAsync(actor, product.Id, null, stop);
        }, stop);

    internal async Task<CatalogProduct> ProductStatusAsync(string hash, int id, SetCatalogStatus input, CancellationToken stop) =>
        await WriteAsync(hash, async actor =>
        {
            actor.DemandOwner();
            var product = await FindProductAsync(id, stop);
            if (product.Version != input.ExpectedVersion) throw Stale();
            product.SetActivity(input.Active, Now);
            Audit(input.Active ? "catalog-product-activated" : "catalog-product-archived", actor, $"catalog:product:{id}");
            await db.SaveChangesAsync(stop);
            return await ProductReadAsync(actor, id, null, stop);
        }, stop);

    internal async Task<CatalogChoice> SaveChoiceAsync(string hash, string kind, int? id, SaveCatalogChoice input, CancellationToken stop) =>
        await WriteAsync(hash, async actor =>
        {
            actor.DemandOwner();
            var name = Required(input.Name, kind == "size" ? 32 : kind == "color" ? 50 : 80);
            if (kind == "category")
            {
                var item = id is int categoryId ? await db.Set<Category>().FindAsync([categoryId], stop) ?? throw StaffFailure.Missing()
                    : new Category { Name = name };
                if (!id.HasValue) db.Add(item);
                (item.Name, item.NameKey, item.IsActive) = (name, CatalogText.Key(name), input.Active);
                await db.SaveChangesAsync(stop);
                Audit("catalog-choice-saved", actor, $"catalog:category:{item.Id}");
                return new CatalogChoice(item.Id, kind, item.Name, item.IsActive);
            }

            var type = kind switch
            {
                "brand" => CatalogKind.Brand, "size" => CatalogKind.Size, "color" => CatalogKind.Color,
                _ => throw StaffFailure.Invalid("Geçersiz katalog türü.")
            };
            var value = id is int valueId ? await db.Set<CatalogValue>().FindAsync([valueId], stop) ?? throw StaffFailure.Missing()
                : new CatalogValue(type, name);
            if (value.Kind != type) throw StaffFailure.Missing();
            if (!id.HasValue) db.Add(value);
            value.Set(name, input.Active);
            await db.SaveChangesAsync(stop);
            Audit("catalog-choice-saved", actor, $"catalog:{kind}:{value.Id}");
            return new CatalogChoice(value.Id, kind, value.Name, value.IsActive);
        }, stop);

    internal async Task<ProductImagePayload> ImageAsync(string hash, int id, int? location, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var query = from product in Products(actor, location)
                    join image in db.Set<ProductImage>().AsNoTracking() on product.Id equals image.ProductId
                    where product.Id == id
                    select image.Png;
        var bytes = await query.SingleOrDefaultAsync(stop) ?? throw StaffFailure.Missing();
        if (IsSeedPlaceholder(bytes))
        {
            var original = await Products(actor, location).SingleAsync(p => p.Id == id, stop);
            var substitute = await (from p in Products(actor, location)
                join i in db.Set<ProductImage>().AsNoTracking() on p.Id equals i.ProductId
                where p.CategoryId == original.CategoryId && p.ProductType == original.ProductType &&
                      p.Color == original.Color && p.StyleCode.StartsWith("AKD-") && p.IsActive && i.Png.Length > 40000
                orderby p.Id select i.Png).FirstOrDefaultAsync(stop);
            bytes = substitute ?? throw StaffFailure.Missing();
        }
        return new ProductImagePayload(bytes);
    }

    // The original sample files remain intact. A real replacement upload immediately takes precedence.
    internal static bool IsSeedPlaceholder(byte[] png) => png.Length is 191 or 35689 &&
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(png)) is
            "008f96b276bd84accb73cea60be22c5af0a7ded4f0b8977c7a99ca3f730b8ad3" or
            "ca38a9b27c144e96742a9833b25e6b749095cf9eea862c88dd502e251f26eaed";

    internal async Task<CatalogCost> CostAsync(string hash, int id, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        actor.DemandOwner();
        actor.Scope(InventoryPermissions.ManageCatalog);
        return new((await FindProductAsync(id, stop)).PurchasePriceKurus);
    }

    internal async Task RemoveAsync(string hash, int id, uint version, bool imageOnly, CancellationToken stop)
    {
        await WriteAsync(hash, async actor =>
        {
            actor.DemandOwner();
            actor.Scope(InventoryPermissions.ManageCatalog);
            var product = await FindProductAsync(id, stop);
            if (product.Version != version) throw Stale();
            var image = await db.Set<ProductImage>().FindAsync([id], stop);
            if (imageOnly)
            {
                if (image is null) throw StaffFailure.Missing();
                db.Remove(image);
                product.UpdatedAt = Now;
            }
            else
            {
                if (await db.Stocks.AnyAsync(x => x.ProductId == id, stop) ||
                    await db.Set<InventoryAdjustment>().AnyAsync(x => x.ProductId == id, stop) ||
                    await db.Set<StockRequestLine>().AnyAsync(x => x.ProductId == id, stop) ||
                    await db.Set<PurchaseOrderLine>().AnyAsync(x => x.ProductId == id, stop) ||
                    await db.Set<SaleOrderLine>().AnyAsync(x => x.ProductId == id, stop))
                    throw StaffFailure.Conflict("Stok veya belge geçmişi var. Ürünü arşivleyebilirsiniz.");
                if (image != null) throw StaffFailure.Conflict("Önce ürüne ait görseli ayrı olarak kaldırın.");
                db.Remove(product);
            }
            Audit(imageOnly ? "catalog-image-removed" : "catalog-product-deleted", actor, $"catalog:product:{id}");
            return true;
        }, stop);
    }

    internal async Task SaveImageAsync(string hash, int id, ProductImagePayload input, CancellationToken stop)
    {
        // CPU-bound inspection runs before acquiring the shared database write lock.
        var actor = await identity.InventoryActorAsync(hash, stop);
        actor.DemandOwner();
        var clean = CatalogPng.Clean(input.Png);
        await WriteAsync(hash, async current =>
        {
            current.DemandOwner();
            var product = await FindProductAsync(id, stop);
            var image = await db.Set<ProductImage>().FindAsync([id], stop);
            if (image is null)
            {
                image = new ProductImage { ProductId = id };
                db.Add(image);
            }
            image.Replace(clean);
            product.UpdatedAt = Now;
            Audit("catalog-image-saved", current, $"catalog:product:{id}");
            return true;
        }, stop);
    }

    private async Task<T> WriteAsync<T>(string hash, Func<StaffActor, Task<T>> action, CancellationToken stop)
    {
        try { return await identity.InventoryWriteAsync(hash, action, stop); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23503" })
        {
            throw StaffFailure.Conflict("Bağlı kayıt bulundu. Ürünü arşivleyebilirsiniz.");
        }
        catch (DbUpdateConcurrencyException) { throw Stale(); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            throw StaffFailure.Conflict("SKU, barkod, varyant, katalog adı veya işlem anahtarı zaten kullanılıyor.");
        }
    }

    private async Task<Product> FindProductAsync(int id, CancellationToken stop) =>
        await db.Products.FindAsync([id], stop) ?? throw StaffFailure.Missing();

    private async Task<CatalogValue> ChoiceAsync(int id, CatalogKind kind, int? previous, CancellationToken stop)
    {
        var item = await db.Set<CatalogValue>().FindAsync([id], stop);
        return item is not null && item.Kind == kind && (item.IsActive || id == previous)
            ? item : throw StaffFailure.Invalid("Geçerli marka, beden ve renk seçin.");
    }

    private static int[] LocationScope(StaffActor actor, string permission, int? site)
    {
        var scope = actor.Scope(permission);
        return site is int id ? (scope.Contains(id) ? [id] : throw StaffFailure.Denied()) : scope;
    }

    private static async Task<PageResult<T>> PageAsync<T>(IQueryable<T> items, InventoryQuery input, CancellationToken stop)
    {
        var page = input.Page ?? 1;
        var size = input.PageSize ?? 25;
        if (page is < 1 or > 100_000 || size is < 1 or > 100)
            throw StaffFailure.Invalid("Sayfa veya sayfa boyutu geçersiz.");
        var count = await items.CountAsync(stop);
        var rows = await items.Skip((page - 1) * size).Take(size).ToArrayAsync(stop);
        return new PageResult<T>(rows, count, page, size);
    }

    private static IOrderedQueryable<T> Sort<T, TKey>(IQueryable<T> values, Expression<Func<T, TKey>> key, bool desc) =>
        desc ? values.OrderByDescending(key) : values.OrderBy(key);
    private static string SearchTerm(string? value) => CatalogText.Key(Optional(value, 80) ?? "");
    private static string Code(string? value)
    {
        var code = Required(value, 48).ToUpperInvariant();
        return AsciiCode(code) ? code : throw StaffFailure.Invalid("SKU veya model kodu geçersiz.");
    }
    private static bool AsciiCode(string value) => value.Length > 0 && value[0] != '-' &&
        value.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'Z' or '-');
    private static string Required(string? value, int size) => Optional(value, size) ?? throw StaffFailure.Invalid("Zorunlu alan boş.");
    private static string? Optional(string? value, int size)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim();
        if (text.Length > size || text.Any(char.IsControl)) throw StaffFailure.Invalid("Metin biçimi veya uzunluğu geçersiz.");
        return text;
    }
    private static string KindText(CatalogKind kind) => kind.ToString().ToLowerInvariant();
    private static StaffFailure Stale() => StaffFailure.Conflict("Kayıt değişti. Güncel veriyi yükleyin.");
    private void Audit(string action, StaffActor actor, string reference, int? location = null) =>
        db.AuditLogs.Add(new AuditLog { Action = action, ActorUserId = actor.User.Id, Reference = reference, LocationId = location, OccurredAt = Now });
}
