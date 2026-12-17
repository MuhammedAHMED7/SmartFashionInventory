using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Assistant;

internal sealed record SizeGuideCandidate(SizeGuideProduct Product, string SizeToken);

internal sealed class SizeGuideCatalog(InventoryDbContext db)
{
    private const int MaximumCandidates = 24;
    private const int QueryLimit = 180;

    internal async Task<SizeGuideFilter[]> FiltersAsync(int site, CancellationToken stop)
    {
        var choices = await Available(site).Select(x => new { x.Product.CategoryId, Category = x.Product.Category.Name, x.Product.ProductType })
            .Distinct().OrderBy(x => x.Category).ThenBy(x => x.ProductType).Take(120).ToArrayAsync(stop);
        return choices.Select(x => new SizeGuideFilter(x.CategoryId, x.Category, x.ProductType)).ToArray();
    }

    internal async Task<SizeGuideCandidate[]> ShortlistAsync(SizeGuideRequest request, CancellationToken stop)
    {
        var stocks = Matching(request);
        var sizes = (await stocks.Select(x => x.Product.SizeOption == null ? x.Product.Size : x.Product.SizeOption.Name)
            .Distinct().OrderBy(size => size).Take(96).ToArrayAsync(stop))
            .Where(size => SizeGuideInput.SizeToken(size) is not null).ToArray();
        if (sizes.Length == 0) return [];

        // Include a representative variant of each supported size before using the rest of the bounded list.
        var representatives = await stocks.Where(x => sizes.Contains(x.Product.SizeOption == null ? x.Product.Size : x.Product.SizeOption.Name))
            .GroupBy(x => x.Product.SizeOption == null ? x.Product.Size : x.Product.SizeOption.Name)
            .Select(group => group.Min(x => x.ProductId)).ToArrayAsync(stop);
        var rows = await Projects(stocks.Where(x => sizes.Contains(x.Product.SizeOption == null ? x.Product.Size : x.Product.SizeOption.Name))
            .OrderByDescending(x => representatives.Contains(x.ProductId)).ThenBy(x => x.ProductId).Take(QueryLimit)).ToArrayAsync(stop);
        var preferred = SizeGuideInput.SizeToken(request.PreferredSize);
        return rows.GroupBy(row => SizeGuideInput.SizeToken(row.Size)!, StringComparer.Ordinal)
            .OrderByDescending(group => group.Key == preferred).ThenBy(group => group.Key, StringComparer.Ordinal)
            .SelectMany(group => group.Take(3).Select((row, index) => (row, index)))
            .OrderBy(x => x.index).Take(MaximumCandidates)
            .Select(x => new SizeGuideCandidate(x.row, SizeGuideInput.SizeToken(x.row.Size)!)).ToArray();
    }

    internal Task<SizeGuideProduct[]> WithChartsAsync(SizeGuideRequest request, string[] skus, CancellationToken stop) =>
        Projects(Matching(request).Where(x => skus.Contains(x.Product.Sku)).OrderBy(x => x.ProductId).Take(64)).ToArrayAsync(stop);

    internal async Task<SizeGuideCandidate[]> CurrentAsync(SizeGuideRequest request, int[] ids, CancellationToken stop)
    {
        var rows = await Projects(Matching(request).Where(x => ids.Contains(x.ProductId))).ToArrayAsync(stop);
        return rows.Select(row => new SizeGuideCandidate(row, SizeGuideInput.SizeToken(row.Size) ?? "")).ToArray();
    }

    private IQueryable<InventoryStock> Available(int site) => db.Stocks.AsNoTracking().Where(s => s.LocationId == site &&
        s.OnHand > s.Reserved && s.Product.IsActive && s.Product.Category.IsActive && s.Product.ProductType != "" &&
        (s.Product.SizeOption == null || s.Product.SizeOption.IsActive) &&
        (s.Product.ColorOption == null || s.Product.ColorOption.IsActive));

    private IQueryable<InventoryStock> Matching(SizeGuideRequest request) => Available(request.LocationId)
        .Where(x => x.Product.CategoryId == request.CategoryId && x.Product.ProductType == request.ProductType);

    private IQueryable<SizeGuideProduct> Projects(IQueryable<InventoryStock> stocks) =>
        from stock in stocks
        let p = stock.Product
        select new SizeGuideProduct(p.Id, p.Sku, p.Name,
            p.SizeOption == null ? p.Size : p.SizeOption.Name, p.ColorOption == null ? p.Color : p.ColorOption.Name,
            p.SalePriceKurus, stock.OnHand - stock.Reserved, db.Set<ProductImage>().Any(i => i.ProductId == p.Id));
}
