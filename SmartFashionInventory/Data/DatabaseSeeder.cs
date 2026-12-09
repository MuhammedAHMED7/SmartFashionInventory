using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Entities;

namespace SmartFashionInventory.Data;

public static class DatabaseSeeder
{
    public static void Initialize(AppDbContext dbContext)
    {
        dbContext.Database.Migrate();

        var categoryNames = new[] { "Erkek", "Bayan", "Çocuk" };
        var categories = dbContext.Categories.ToList();

        foreach (var categoryName in categoryNames)
        {
            if (categories.All(category => !string.Equals(category.Ad, categoryName, StringComparison.OrdinalIgnoreCase)))
            {
                var category = new Category
                {
                    Ad = categoryName,
                    Aciklama = $"{categoryName} ürünleri"
                };
                dbContext.Categories.Add(category);
                categories.Add(category);
            }
        }

        dbContext.SaveChanges();

        if (!dbContext.Sellers.Any())
        {
            dbContext.Sellers.Add(new Seller
            {
                KullaniciAdi = "satici",
                Sifre = "1234",
                AdSoyad = "Mağaza Satıcısı"
            });
            dbContext.SaveChanges();
        }

        if (!dbContext.Products.Any())
        {
            var categoryByName = dbContext.Categories
                .Where(category => categoryNames.Contains(category.Ad))
                .ToDictionary(category => category.Ad, StringComparer.OrdinalIgnoreCase);

            dbContext.Products.AddRange(
                CreateExampleProduct("Erkek", "Klasik Gömlek", "ModaLine", "M", "Beyaz", 450m, 799m, 18, 5, categoryByName),
                CreateExampleProduct("Bayan", "Günlük Elbise", "StyleCo", "S", "Mavi", 650m, 1199m, 12, 4, categoryByName),
                CreateExampleProduct("Çocuk", "Kapüşonlu Sweatshirt", "MiniWear", "8-10", "Kırmızı", 300m, 549m, 9, 3, categoryByName));

            dbContext.SaveChanges();
        }
    }

    private static Product CreateExampleProduct(
        string categoryName,
        string ad,
        string marka,
        string beden,
        string renk,
        decimal alisFiyati,
        decimal satisFiyati,
        int stokAdedi,
        int kritikStokEsigi,
        IReadOnlyDictionary<string, Category> categoryByName)
    {
        return new Product
        {
            Ad = ad,
            Marka = marka,
            KategoriId = categoryByName[categoryName].Id,
            Beden = beden,
            Renk = renk,
            AlisFiyati = alisFiyati,
            SatisFiyati = satisFiyati,
            StokAdedi = stokAdedi,
            KritikStokEsigi = kritikStokEsigi
        };
    }
}
