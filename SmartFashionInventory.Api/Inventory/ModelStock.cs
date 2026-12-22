using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Inventory;

internal sealed partial class CatalogService
{
    internal async Task<PageResult<StockModel>> ModelsAsync(string hash, InventoryQuery input, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash,stop);
        var sites = LocationScope(actor,InventoryPermissions.InventoryRead,input.LocationId);
        var permitted = db.Stocks.AsNoTracking().Where(s=>sites.Contains(s.LocationId));
        var products = FilterProducts(db.Products.AsNoTracking(),input);
        var matches = permitted.Where(s=>products.Any(p=>p.Id==s.ProductId));
        if (input.Low is bool low)
            matches = matches.Where(s=>(s.OnHand-s.Reserved<=s.LowStockThreshold)==low);
        var styles = matches.Select(s=>s.Product.StyleCode);
        // Filters find models. The denominator and totals include the entire authorized assortment
        // at the selected location(s), even when the matching SKU is temporarily sold out.
        var scope = permitted.Where(s=>styles.Contains(s.Product.StyleCode));
        var models = scope.GroupBy(s=>s.Product.StyleCode).Select(g=>new
        {
            Style=g.Key, Name=g.Min(x=>x.Product.Name)!,
            Price=g.Min(x=>x.Product.SalePriceKurus), Maximum=g.Max(x=>x.Product.SalePriceKurus),
            Stock=g.Sum(x=>(long)x.OnHand), Reserved=g.Sum(x=>(long)x.Reserved),
            Free=g.Sum(x=>(long)x.OnHand-x.Reserved),
            Sites=g.Select(x=>x.LocationId).Distinct().Count(),
            Critical=g.Count(x=>x.OnHand-x.Reserved<=x.LowStockThreshold),
            Sizes=g.Select(x=>x.Product.SizeOption==null ? x.Product.Size : x.Product.SizeOption.Name).Distinct().Count(),
            Colors=g.Select(x=>x.Product.ColorOption==null ? x.Product.Color : x.Product.ColorOption.Name).Distinct().Count(),
            AvailableSizes=g.Where(x=>x.OnHand>x.Reserved && x.Product.IsActive)
                .Select(x=>x.Product.SizeOption==null ? x.Product.Size : x.Product.SizeOption.Name).Distinct().Count(),
            AvailableColors=g.Where(x=>x.OnHand>x.Reserved && x.Product.IsActive)
                .Select(x=>x.Product.ColorOption==null ? x.Product.Color : x.Product.ColorOption.Name).Distinct().Count()
        });
        var desc = input.Desc==true;
        var ordered = input.Sort switch
        {
            "price"=>Sort(models,x=>x.Price,desc),
            "available"=>Sort(models,x=>x.Free,desc),
            "onHand"=>Sort(models,x=>x.Stock,desc),
            "style"=>Sort(models,x=>x.Style,desc),
            "low"=>Sort(models,x=>x.Critical,desc),
            _=>Sort(models,x=>x.Name,desc)
        };
        var page = await PageAsync(ordered.ThenBy(x=>x.Style),input,stop);
        var codes = page.Items.Select(x=>x.Style).ToArray();
        var photoSites = actor.Profile.Permissions.Contains(InventoryPermissions.CatalogRead)
            ? sites.Intersect(actor.Scope(InventoryPermissions.CatalogRead)).ToArray() : [];
        var photos = await (from s in permitted
            join i in db.Set<ProductImage>() on s.ProductId equals i.ProductId
            where photoSites.Contains(s.LocationId) && codes.Contains(s.Product.StyleCode)
            group s by s.Product.StyleCode into g
            select new { Style=g.Key,Id=g.Min(s=>s.ProductId) }).ToDictionaryAsync(x=>x.Style,x=>x.Id,stop);
        return new(page.Items.Select(m=>new StockModel(m.Style,m.Name,photos.GetValueOrDefault(m.Style),
            photos.ContainsKey(m.Style),m.Price,m.Maximum,m.Free,m.Stock,m.Reserved,m.Sizes,m.AvailableSizes,
            m.Colors,m.AvailableColors,m.Sites,m.Critical)).ToArray(),page.Total,input.Page ?? 1,input.PageSize ?? 25);
    }
}
