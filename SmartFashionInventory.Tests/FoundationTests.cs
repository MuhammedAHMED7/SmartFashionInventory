using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Core.Application;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed class FoundationTests
{
    [Fact]
    public void DemoInventoryMatchesOpeningLedger()
    {
        var demo = DemoInventory.Create();
        var variants = demo.Stocks.Select(stock => stock.Product).Distinct().ToArray();
        Assert.Equal(36, variants.Length);
        Assert.Equal(36, variants.Select(product => product.Sku).Distinct().Count());
        Assert.Equal(new[] { "Erkek", "Kadın", "Çocuk" }, variants.Select(product => product.Category.Name).Distinct());
        Assert.Equal(4, demo.Stocks.Select(stock => stock.Location.Code).Distinct().Count());
        Assert.Equal(72, demo.Stocks.Count);
        Assert.Contains(demo.Stocks, stock => stock.OnHand == 0);
        Assert.Contains(demo.Stocks, stock => stock.Available > 0 && stock.Available <= stock.LowStockThreshold);
        Assert.Equal(demo.Stocks.Count, demo.Movements.Select(movement => movement.Reference).Distinct().Count());
        foreach (var stock in demo.Stocks)
        {
            var movement = Assert.Single(demo.Movements, movement => movement.Stock == stock);
            Assert.Equal(0, movement.Before);
            Assert.Equal(stock.OnHand, movement.After);
            Assert.Equal(stock.OnHand, movement.Delta);
            Assert.Equal(0, stock.Reserved);
            Assert.True(stock.Product.SalePriceKurus > stock.Product.PurchasePriceKurus);
        }
    }

    [Theory]
    [InlineData("http://localhost:7147")]
    [InlineData("https://a:b@localhost:7147")]
    [InlineData("https://localhost:7147/health")]
    [InlineData("https://localhost:7147/?token=something")]
    [InlineData("https://localhost:7147/#sample")]
    public void DesktopRejectsUnsafeOrAmbiguousAddresses(string address) =>
        Assert.False(DesktopApiClient.TryParseBaseAddress(address, out _));

    [Fact]
    public void ConnectionConfigurationSeparatesLegacyRemoteAndLocalTargets()
    {
        Assert.False(InventoryDatabaseOptions.TryValidate(
            "Host=127.0.0.1;Database=legacy;Username=fixture", false, out _, out _));
        Assert.False(InventoryDatabaseOptions.TryValidate(
            "Host=database.example.invalid;Database=sfi_v3_dev_1;Username=fixture;SSL Mode=Require", false, out _, out _));
        Assert.False(InventoryDatabaseOptions.TryValidate(
            "Host=database.example.invalid;Database=sfi_v3_dev_1;Username=fixture;SSL Mode=VerifyFull", true, out _, out _));
        Assert.False(InventoryDatabaseOptions.TryValidate(
            "Host=127.0.0.1;Database=sfi_v3_prod_1;Username=fixture", true, out _, out _));
        Assert.True(InventoryDatabaseOptions.TryValidate(
            "Host=127.0.0.1;Database=sfi_v3_test_1;Username=fixture;Include Error Detail=true;Log Parameters=true",
            true, out var connection, out var database));
        Assert.Equal("sfi_v3_test_1", database);
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection);
        Assert.False(settings.IncludeErrorDetail);
        Assert.False(settings.LogParameters);
    }

    [Fact]
    public void ModelAndMigrationSnapshotAgreeOffline()
    {
        using var context = new DesignTimeInventoryDbContextFactory().CreateDbContext([]);
        Assert.Equal("sfi_v3", context.Model.GetDefaultSchema());
        Assert.False(context.Database.HasPendingModelChanges());
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(InventoryStock));
        Assert.True(entity!.FindProperty("Version")!.IsConcurrencyToken);
        var sql = context.Database.GenerateCreateScript();
        Assert.Contains("UX_Users_OnePrimaryManager", sql, StringComparison.Ordinal);
        Assert.Contains("CK_InventoryStocks_Balances", sql, StringComparison.Ordinal);
        Assert.Contains("CK_Products_CanonicalSku", sql, StringComparison.Ordinal);
    }
}
