using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.InventoryUi;
using SmartFashionInventory.OperationsUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.SalesUi;
using SmartFashionInventory.Services;
using System.IO;
using System.Net.Http;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [ShowcaseFact]
    public async Task PremiumWorkspace()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        await using var api = await TestApi.StartAsync("Development",runtime,settings:["--Gemini:ApiKey="]);
        var dir = Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE");
        await RunOnDesktopAsync(async () =>
        {
            var temp = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(temp));
            using var http = api.CreateClient();
            var client = new StaffApiClient(http);
            var profile = await client.SignInAsync(false, new(DemoUsers[3], Credential(3)));
            var overview = await client.GetAsync<WorkspaceOverview>("/reports/overview");
            Assert.Equal(7, overview.Week.Length);
            Assert.Equal(overview.Today[0].Value, overview.Week[0].Value);
            var catalog = await client.GetAsync<PageResult<CatalogProduct>>("/catalog/variants?sort=price&active=true");
            var sample = catalog.Items.First();
            var error = await Assert.ThrowsAsync<StaffApiException>(() => client.GetAsync<CatalogCost>($"/catalog/variants/{sample.Id}/cost"));
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, error.Status);
            var denied = await Assert.ThrowsAsync<StaffApiException>(() => client.GetAsync<PageResult<StockRow>>("/inventory/balances?locationId=2147483647"));
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, denied.Status);
            var allowed = profile.Locations.Select(l => l.Id).ToArray();
            var items = await client.GetAsync<PageResult<StockRow>>("/inventory/balances?pageSize=100");
            Assert.All(items.Items, x => Assert.Contains(x.LocationId, allowed));
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "Europe/Istanbul").Date);
            var start = new DateTimeOffset(today.AddDays(-6).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(3)).ToUniversalTime();
            var authorized = db.Set<RegisterSale>().Where(x => x.Order.SellerId == profile.Id && allowed.Contains(x.Order.LocationId));
            var units = await authorized.Where(x => x.At >= start && x.At < start.AddDays(7))
                .SelectMany(x => x.Lines).SumAsync(l => (long)l.Quantity);
            Assert.Equal(units, overview.Week.Sum(x => x.Value));
            var totals = await client.GetAsync<OperationsDashboard>("/reports/dashboard");
            Assert.Equal(totals.Metrics.Single(m => m.Label == "Kullanılabilir Stok").Value, overview.Categories.Sum(x => x.Value));
            Console.WriteLine("CHECK scoped sales / inventory / cost");
            using var shell = new StaffDashboard(client,profile);
            shell.Show();
            shell.Size = new Size(1366,768);
            await HomeReadyAsync(shell);
            await Task.Delay(650);
            await EvidenceAsync(dir,"after-home",shell);
            Assert.Equal(new Size(1366,768), shell.Size);
            Assert.DoesNotContain(Elements(shell), c => c.Tag as string == "Mağaza Ayarları");
            shell.BeginInvoke(() => Click(shell, "Yeni Satış"));
            await EventuallyAsync(() => Application.OpenForms.OfType<SaleCartForm>().Any(), "new sale shortcut");
            Application.OpenForms.OfType<SaleCartForm>().Single().Close();
            NavigateRail(shell, "Ana Sayfa");
            await HomeReadyAsync(shell);
            shell.BeginInvoke(() => Click(shell, "Beden Rehberi"));
            await EventuallyAsync(() => Application.OpenForms.OfType<SizeGuideForm>().Any(), "size guide shortcut");
            Application.OpenForms.OfType<SizeGuideForm>().Single().Close();
            NavigateRail(shell, "Ana Sayfa");
            await HomeReadyAsync(shell);
            Click(shell, "Ürün Ara");
            await SwitchToProductTableAsync(shell);
            await EventuallyAsync(()=>Elements(shell).OfType<GridControl>().Any(g=>g.Visible&&g.DataSource is CatalogProduct[] {Length:>0}),"products");
            var workspace = await VisibleWorkspaceAsync<CatalogWorkspace>(shell);
            var grid = Elements(workspace).OfType<GridControl>().Single(g => g.Visible);
            var view = (GridView)grid.MainView;
            await Task.Delay(550);
            await EvidenceAsync(dir,"after-products",shell);
            var row = (CatalogProduct)view.GetRow(0);
            var price = view.Columns["SalePriceKurus"];
            Assert.Contains("₺", view.GetRowCellDisplayText(0, price));
            Assert.Equal(DevExpress.XtraGrid.Columns.FixedStyle.Left, price.Fixed);
            ClickGrid(grid, 1);
            await EventuallyAsync(() => Elements(workspace).Any(c => c.Visible && c.Text == "Sepete Ekle"), "preview");
            await EvidenceAsync(dir,"preview",shell);
            await Task.Delay(SystemInformation.DoubleClickTime + 50);
            shell.BeginInvoke(() => ClickGrid(grid, 2));
            await EventuallyAsync(() => Application.OpenForms.Cast<Form>().Any(f => f.Text == "Ürün Detayları"),"double click");
            var dialog = Application.OpenForms.Cast<Form>().Single(f => f.Text == "Ürün Detayları");
            Assert.Contains(Elements(dialog), c => c.Text.Contains(row.Sku));
            await EvidenceAsync(dir,"details",dialog);
            dialog.Close();
            await Task.Delay(200);
            shell.BeginInvoke(() => Click(workspace,"Sepete Ekle"));
            await EventuallyAsync(()=> Application.OpenForms.OfType<SaleCartForm>().Any(), "cart");
            var cart = Application.OpenForms.OfType<SaleCartForm>().Single();
            await EventuallyAsync(() => Elements(cart).Any(c => c.Text.Contains("sepete eklendi")), "validated product");
            await EvidenceAsync(dir, "cart",cart);
            cart.Close();
            await Task.Delay(200);
            NavigateRail(shell,"Ürünler");
            price.SortOrder = DevExpress.Data.ColumnSortOrder.Descending;
            await EventuallyAsync(() => grid.DataSource is CatalogProduct[] a && a.Length > 1 && a.First().SalePriceKurus > a.Last().SalePriceKurus, "price sorting");
            var max = Field<TextEdit>(workspace,"En çok ₺");
            max.Text = (sample.SalePriceKurus / 100m).ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
            Field<TextEdit>(workspace, "Ürün adı veya SKU").Text = sample.Sku;
            Click(workspace, "Yenile");
            await EventuallyAsync(() => grid.DataSource is CatalogProduct[] {Length:1} list && list[0].Id == sample.Id, "filter");
            NavigateRail(shell,"Stok Yönetimi");
            await EventuallyAsync(()=>Elements(shell).OfType<GridControl>().Any(g=>g.Visible&&g.DataSource is StockModel[] {Length:>0}),"style list");
            Click(await VisibleWorkspaceAsync<CatalogWorkspace>(shell),"Beden ve konumları aç");
            await EventuallyAsync(()=>Elements(shell).OfType<GridControl>().Any(g=>g.Visible&&g.DataSource is StockRow[] {Length:>0}),"stock");
            var balances = Elements(shell).OfType<GridControl>().Single(g=>g.Visible && g.DataSource is StockRow[]);
            var stock = (StockRow)((GridView)balances.MainView).GetRow(0);
            var matching = await client.GetAsync<CatalogProduct>($"/catalog/variants/{stock.ProductId}?locationId={stock.LocationId}");
            Assert.Equal(matching.SalePriceKurus, stock.SalePriceKurus);
            ClickGrid(balances,1);
            await EventuallyAsync(()=>Elements(shell).Any(c=>c.Visible && c.Text.Contains(stock.Sku)), "stock preview");
            await EvidenceAsync(dir,"stock",shell);
            Console.WriteLine("CHECK product / stock / clicks / cart / filter / sort");
            NavigateRail(shell, "Ayarlar");
            Assert.Equal("Ayarlar",shell.ActivePage);
            var settings = Elements(shell).OfType<PersonalSettings>().Single();
            await EvidenceAsync(dir,"after-settings",shell);
            shell.BeginInvoke(() => Click(settings, "Kullanım Kılavuzu"));
            await EventuallyAsync(() => Application.OpenForms.Cast<Form>().Any(f => f.Text == "Kullanım Kılavuzu"), "guide");
            var guide = Application.OpenForms.Cast<Form>().Single(f => f.Text == "Kullanım Kılavuzu");
            Assert.Contains(Elements(guide), c => c.Text.Contains("Ürünler ve stok"));
            guide.Close();
            Field<ComboBoxEdit>(settings,"Tema").SelectedIndex = 1;
            foreach(var choice in Elements(settings).OfType<CheckEdit>()) choice.Checked = !choice.Checked;
            Click(settings,"Ayarları Kaydet");
            Assert.True(shell.SidebarCollapsed && CrimsonTheme.IsDark);
            await EvidenceAsync(dir,"dark-settings",shell);
            shell.Close();
            await Task.Delay(200);
            using var restored = DesktopAppearance.UseForTest(new DesktopAppearance(temp));
            Assert.True(DesktopAppearance.Current.Preferences is { Compact:true, Toasts:false, LargeText:true, Dark:true });
            using var reopened = new StaffDashboard(client,profile);
            // Use an actual child window for a full-HD layout even on a smaller monitor.
            using var viewport = new Form { Text = "Full HD", AutoScroll = true, Size = new Size(1200, 720) };
            reopened.TopLevel = false;
            reopened.FormBorderStyle = FormBorderStyle.None;
            viewport.Controls.Add(reopened);
            viewport.Show();
            reopened.Show();
            await HomeReadyAsync(reopened);
            // WM_GETMINMAXINFO otherwise clamps the test child to the physical monitor.
            Assert.True(SetWindowPos(reopened.Handle, 0, 0, 0, 1920, 1080, 0x0400 | 0x0010 | 0x0004 | 0x0002));
            await Task.Delay(550);
            Assert.True(reopened.SidebarCollapsed && CrimsonTheme.IsDark);
            Console.WriteLine("CHECK restarted size " + reopened.Size);
            await EvidenceAsync(dir, "dark-home",reopened);
            Assert.Equal(new Size(1920,1080), reopened.Size);
            NavigateRail(reopened, "Ürünler");
            await SwitchToProductTableAsync(reopened);
            await EventuallyAsync(() => Elements(reopened).OfType<GridControl>().Any(g => g.Visible && g.DataSource is CatalogProduct[] {Length:>0}), "dark grid");
            await Task.Delay(600);
            await EvidenceAsync(dir, "dark-products",reopened);
            NavigateRail(reopened,"Ayarlar");
            Click(Elements(reopened).OfType<PersonalSettings>().Single(), "Okunmuş");
            Assert.Equal("Bildirimler",reopened.ActivePage);
            Assert.Equal(2,Field<ComboBoxEdit>(reopened,"Okuma durumu").SelectedIndex);
            await Task.Delay(350);
            reopened.Close();
            viewport.Close();
            await client.SignOutAsync();
            DesktopAppearance.Current.Update(DesktopPreferences.Default);
            foreach (var i in new[] {0,1,2,4,5,6})
            {
                using var session = api.CreateClient();
                var staff = new StaffApiClient(session);
                var person = await staff.SignInAsync(i == 0,new(DemoUsers[i],Credential(i)));
                using var panel = new StaffDashboard(staff,person);
                panel.Show();
                panel.Size = new Size(1366,768);
                await HomeReadyAsync(panel);
                await Task.Delay(300);
                Assert.Equal(i == 0, Elements(panel).Any(c => c.Tag as string == "Mağaza Ayarları"));
                await EvidenceAsync(dir, "role-" + i,panel);
                Console.WriteLine("CHECK role " + i);
                panel.Close();
                await staff.SignOutAsync();
            }
        },TimeSpan.FromMinutes(2));
        await api.StopAsync();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint GridMessage(nint window, uint msg, nint key, nint position);

    private static void ClickGrid(GridControl grid, int clicks)
    {
        var view = (GridView)grid.MainView;
        var y = Enumerable.Range(1, grid.Height - 1).First(v => view.CalcHitInfo(new Point(110,v)).RowHandle == 0) + 12;
        var position = (y << 16) | 110;
        GridMessage(grid.Handle, 0x200, 0, position);
        GridMessage(grid.Handle, 0x201, 1, position);
        GridMessage(grid.Handle, 0x202, 0, position);
        if (clicks == 1) return;
        GridMessage(grid.Handle, 0x203, 1, position);
        GridMessage(grid.Handle, 0x202, 0, position);
    }
}
