using System.IO;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.InventoryUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.SalesUi;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [ShowcaseFact]
    public async Task SalesHomeNavigation()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        await using var api = await TestApi.StartAsync("Development", runtime, settings:["--Gemini:ApiKey="]);
        var dir = Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE");
        await RunOnDesktopAsync(async () =>
        {
            using var prefs = DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
            DesktopAppearance.Current.SetBrand("Fashion", null, false);
            using var http = api.CreateClient();
            var client = new StaffApiClient(http);
            var profile = await client.SignInAsync(false, new(DemoUsers[3], Credential(3)));
            using var window = new StaffDashboard(client,profile);
            window.Show();
            window.Size = new Size(1366,768);
            await HomeReadyAsync(window);
            var home = await VisibleWorkspaceAsync<SalesHome>(window);
            await EvidenceAsync(dir,"seller-day",window);
            var data = await client.GetAsync<WorkspaceOverview>("/reports/overview");
            Assert.Equal(4, data.Popular.Length);
            var low = await client.GetAsync<PageResult<StockRow>>("/inventory/balances?low=true&active=true&sort=available&pageSize=3");
            Assert.NotEmpty(low.Items);
            var first = low.Items[0];
            var popular = data.Popular[0];
            async Task Detail(string accessibleName, string sku)
            {
                var button = KeyButton(home, accessibleName);
                window.BeginInvoke(() => button.PerformClick());
                await EventuallyAsync(() => Application.OpenForms.Cast<Form>().Any(f => f.Text == "Ürün Detayları"),"details from home");
                var details = Application.OpenForms.Cast<Form>().Single(f => f.Text == "Ürün Detayları");
                Assert.Contains(Elements(details), c => c.Text.Contains(sku));
                details.Close();
                await Task.Delay(150);
                Assert.Equal("Ana Sayfa",window.ActivePage);
            }
            await Detail("Çok satan " + popular.Sku, popular.Sku);
            await Detail("Kritik ürün " + first.Sku, first.Sku);
            Click(home, "Kasada bekleyen");
            var sales = await VisibleWorkspaceAsync<SalesWorkspace>(window);
            await EventuallyAsync(() => Elements(sales).OfType<GridControl>().Any(g => g.Visible && g.MainView is GridView v && v.RowCount > 0), "pending queue");
            Assert.Equal("Bekleyen Satış Talepleri", Field<ComboBoxEdit>(sales, "Satış görünümü").Text);
            var view = (GridView)Elements(sales).OfType<GridControl>().Single(g => g.Visible).MainView;
            Assert.All(Enumerable.Range(0,view.RowCount), i => Assert.Equal("Kasada Bekliyor", view.GetRowCellDisplayText(i, "Status")));
            await EvidenceAsync(dir, "queue", window);
            NavigateRail(window,"Ana Sayfa");
            await HomeReadyAsync(window);
            Click(home, "Tümünü gör");
            var stocks = await VisibleWorkspaceAsync<CatalogWorkspace>(window);
            await EventuallyAsync(() => Elements(stocks).OfType<GridControl>().Any(g =>
                g.Visible && g.AccessibleName == "Kritik Stok" && g.DataSource is StockModel[] {Length:>0} rows && rows.All(r => r.Critical>0)), "critical stock");
            var quick = Field<TextEdit>(window, "Genel ürün araması");
            var command = typeof(StaffDashboard).GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            Assert.True((bool)command.Invoke(window, [new Message(), Keys.Control | Keys.K])!);
            Assert.True(quick.ContainsFocus);
            quick.Text = popular.Sku;
            Click(window,"Ürün Ara");
            await SwitchToProductTableAsync(window);
            await EventuallyAsync(() => Elements(window).OfType<GridControl>().Any(g =>
                g.Visible && g.DataSource is CatalogProduct[] {Length:1} rows && rows[0].Id == popular.Id), "scoped global search");
            NavigateRail(window,"Ana Sayfa");
            await HomeReadyAsync(window);
            KeyButton(window,"Koyu temaya geç").PerformClick();
            Assert.True(CrimsonTheme.IsDark);
            await EvidenceAsync(dir,"seller-night",window);
            var online = Elements(window).FirstOrDefault(c=>c.Text.Contains("Çevrimiçi"));
            Assert.True(online is { Visible:true, Width: >0, Height: >0 }, "connection status");
            Console.WriteLine("CHECK overview cards, detail, queue, critical list, SKU search and theme");
            window.Close();
            await client.SignOutAsync();
        },TimeSpan.FromMinutes(2));
        await api.StopAsync();
    }
}
