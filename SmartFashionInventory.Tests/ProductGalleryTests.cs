using System.IO;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.InventoryUi;
using SmartFashionInventory.OperationsUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.SalesUi;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    private static async Task SwitchToProductTableAsync(StaffDashboard window)
    {
        var catalog = await VisibleWorkspaceAsync<CatalogWorkspace>(window);
        await EventuallyAsync(() => Elements(catalog).OfType<SimpleButton>().Any(x =>
            x.AccessibleName == "Ürün görünümünü değiştir" && x.Visible && x.Enabled), "catalog view toggle");
        var toggle = KeyButton(catalog,"Ürün görünümünü değiştir");
        if (toggle.Text == "Tablo Görünümü") toggle.PerformClick();
        await EventuallyAsync(() => Elements(catalog).OfType<GridControl>().Any(x => x.Enabled && x.Visible &&
            x.DataSource is CatalogProduct[]), "table ready");
    }

    [ShowcaseFact]
    public async Task ProductGalleryNavigation()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        await using var api = await TestApi.StartAsync("Development",runtime,settings:["--Gemini:ApiKey="]);
        var dir = Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE");
        await RunOnDesktopAsync(async () =>
        {
            using var pref = DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))));
            DesktopAppearance.Current.SetBrand("Fashion",null,false);
            using var http = api.CreateClient();
            var client = new StaffApiClient(http);
            var profile = await client.SignInAsync(false, new(DemoUsers[3],Credential(3)));
            using var shell = new StaffDashboard(client,profile);
            shell.Show();
            shell.Size = new Size(1366,768);
            await HomeReadyAsync(shell);
            var home = await VisibleWorkspaceAsync<SalesHome>(shell);
            await EvidenceAsync(dir,"home-ai",shell);
            Click(home,"Yapay Zekâ Asistanı");
            await VisibleWorkspaceAsync<RetailAssistantForm>(shell);
            Assert.Equal("Yapay Zekâ Asistanı",shell.ActivePage);
            NavigateRail(shell,"Ürünler");
            var catalog = await VisibleWorkspaceAsync<CatalogWorkspace>(shell);
            var cards = Field<ProductCards>(catalog,"Ürün Kartları");
            var grid = Elements(catalog).OfType<GridControl>().Single(x=>x.AccessibleName=="Ürünler");
            CatalogProduct[] Rows() => (CatalogProduct[])grid.DataSource;
            bool Preview() => Elements(catalog).OfType<SimpleButton>().Any(x=>x.Visible && x.Text=="Sepete Ekle");
            await EventuallyAsync(()=> cards.Visible && cards.Controls.Count==6 && Elements(cards).OfType<CatalogPhoto>()
                .Count(p=>p.Image!=null)==6, "six photos");
            await EventuallyAsync(Preview,"selected product");
            Assert.DoesNotContain(Elements(catalog), c=>c.Text is "Ürün Ekle" or "Ürün Düzenle");
            foreach (var action in new[] { "Sepete Ekle", "Adedi artır", "Adedi azalt" })
            {
                var control = KeyButton(catalog,action);
                Assert.True(control.Height is >25 and <=50,$"{action} height {control.Height}");
                Assert.True(control.Parent!.ClientRectangle.Contains(control.Bounds),action);
            }
            Assert.All(cards.Controls.Cast<Control>(), c=> Assert.True(cards.ClientRectangle.Contains(c.Bounds),$"Tile {c.Bounds} outside {cards.ClientRectangle}"));
            await EvidenceAsync(dir,"products-day",shell);
            KeyButton(shell,"Koyu temaya geç").PerformClick();
            Assert.True(CrimsonTheme.IsDark);
            await EvidenceAsync(dir,"products-night",shell);
            using (var host = new Form { Size=new Size(1200,720), AutoScroll=true })
            using (var full = new StaffDashboard(client,profile) { TopLevel=false,FormBorderStyle=FormBorderStyle.None })
            {
                host.Controls.Add(full);
                host.Show();
                full.Show();
                await HomeReadyAsync(full);
                Assert.True(SetWindowPos(full.Handle,0,0,0,1920,1080,0x0400 | 0x0010 | 0x0004 | 0x0002));
                NavigateRail(full,"Ürünler");
                var embedded = await VisibleWorkspaceAsync<CatalogWorkspace>(full);
                var bounds = embedded.Parent!.ClientSize;
                Assert.True(SetWindowPos(embedded.Handle,0,0,0,bounds.Width,bounds.Height,0x0400 | 0x0010 | 0x0004 | 0x0002));
                await EventuallyAsync(()=>Elements(full).OfType<CatalogPhoto>().Count(p=>p.Visible && p.Image!=null)==7,"full HD photos");
                Assert.Equal(new Size(1920,1080),full.Size);
                await EvidenceAsync(dir,"full-night",full);
                full.Close();
                host.Close();
            }
            Console.WriteLine("CHECK AI / six products / themes");
            var second = Rows()[1];
            var photo = Elements(cards.Controls[1]).OfType<CatalogPhoto>().Single();
            void InvokePhoto(string method) => typeof(Control).GetMethod(method,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(photo,[EventArgs.Empty]);
            InvokePhoto("OnClick");
            await EventuallyAsync(()=>Elements(catalog).Any(c=>c.Text=="SKU: "+second.Sku) && Preview(),"selected SKU");
            shell.BeginInvoke(()=>InvokePhoto("OnDoubleClick"));
            await EventuallyAsync(()=>Application.OpenForms.Cast<Form>().Any(f=>f.Text=="Ürün Detayları"),"double click details");
            var dialog = Application.OpenForms.Cast<Form>().Single(f=>f.Text=="Ürün Detayları");
            Assert.Contains(Elements(dialog),c=>c.Text.Contains(second.Sku));
            dialog.Close();
            await Task.Delay(200);
            var alternative = Elements(catalog).OfType<SimpleButton>().First(x=>x.Enabled && x.Visible &&
                x.Text.StartsWith("Beden ") && x.Text!="Beden "+second.Size);
            alternative.PerformClick();
            await EventuallyAsync(()=>Preview() && Elements(catalog).Any(c=>c.Text.StartsWith("SKU: ") && c.Text!="SKU: "+second.Sku),"variant change");
            var qty = Field<SpinEdit>(catalog,"Ürün adedi");
            Assert.True(qty.Properties.MaxValue>=2);
            KeyButton(catalog,"Adedi azalt").PerformClick();
            Assert.Equal(1,qty.Value);
            KeyButton(catalog,"Adedi artır").PerformClick();
            Assert.Equal(2,qty.Value);
            shell.BeginInvoke(()=>Click(catalog,"Sepete Ekle"));
            await EventuallyAsync(()=>Application.OpenForms.OfType<SaleCartForm>().Any(),"cart");
            var cart = Application.OpenForms.OfType<SaleCartForm>().Single();
            await EventuallyAsync(()=>Elements(cart).Any(c=>c.Text.Contains("sepete eklendi")),"current availability");
            Assert.Equal(2,Field<SpinEdit>(cart,"Sepet Miktarı").Value);
            cart.Close();
            await Task.Delay(200);
            Console.WriteLine("CHECK SKU / detail / size / quantity");
            NavigateRail(shell,"Ürünler");
            var sort = Field<ComboBoxEdit>(catalog,"Ürün sıralaması");
            var cheapest = await client.GetAsync<PageResult<CatalogProduct>>("/catalog/variants?byStyle=true&sort=price&desc=false&pageSize=6");
            sort.SelectedIndex=1;
            await EventuallyAsync(()=>sort.Enabled && Rows().Select(p=>p.Id).SequenceEqual(cheapest.Items.Select(p=>p.Id)),"ascending");
            var descending = await client.GetAsync<PageResult<CatalogProduct>>("/catalog/variants?byStyle=true&sort=price&desc=true&pageSize=6");
            Assert.True(cheapest.Items[0].SalePriceKurus<descending.Items[0].SalePriceKurus);
            Console.WriteLine("CHECK sorted page distinct prices: " + descending.Items.Select(p=>p.SalePriceKurus).Distinct().Count());
            sort.SelectedIndex=2;
            await EventuallyAsync(()=>sort.Enabled && Rows().Select(p=>p.Id).SequenceEqual(descending.Items.Select(p=>p.Id)),"price sort");
            Assert.Equal(Rows().Select(p=>p.SalePriceKurus).OrderDescending(),Rows().Select(p=>p.SalePriceKurus));
            var first = Rows()[0].Id;
            Click(catalog,"Sonraki");
            await EventuallyAsync(()=>sort.Enabled && Rows()[0].Id!=first,"next page");
            Click(catalog,"Önceki");
            await EventuallyAsync(()=>sort.Enabled && Rows()[0].Id==first,"previous page");
            Click(catalog,"Fiyat ve filtreler");
            Field<TextEdit>(catalog,"En çok ₺").Text=(cheapest.Items[0].SalePriceKurus/100m).ToString("0.00",System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
            Click(catalog,"Ara / Filtrele");
            await EventuallyAsync(()=>sort.Enabled && Rows().Length>0 && Rows().All(x=>x.SalePriceKurus==cheapest.Items[0].SalePriceKurus),"price ceiling");
            KeyButton(catalog,"Filtreleri temizle").PerformClick();
            await EventuallyAsync(()=>sort.Enabled && sort.SelectedIndex==0 && Rows().Select(x=>x.SalePriceKurus).Distinct().Count()>1,"clear");
            Click(catalog,"Fiyat ve filtreler");
            await SwitchToProductTableAsync(shell);
            Assert.True(grid.Visible && !cards.Visible);
            KeyButton(catalog,"Ürün görünümünü değiştir").PerformClick();
            await EventuallyAsync(()=>cards.Visible && Preview(),"back to cards");
            // The academic fixture uses one colour per style. Inject a temporary family into the
            // presentation layer only. Images and balance requests still use scoped test products.
            var original = Rows()[0];
            var other = Rows()[1] with { Color="Bordo", Size=original.Size, StyleCode=original.StyleCode };
            var empty = original with { Id=int.MaxValue, Size="XXS", AvailableAtLocation=0, LowStock=true };
            var display = typeof(CatalogWorkspace).GetMethod("InspectAsync",
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
            await (Task)display.Invoke(catalog,[original,null,new[]{original,other,empty}])!;
            Assert.False(KeyButton(catalog,"Beden XXS").Enabled);
            KeyButton(catalog,"Renk Bordo").PerformClick();
            await EventuallyAsync(()=>Elements(catalog).Any(c=>c.Text=="SKU: "+other.Sku) &&
                Elements(catalog).Any(c=>c.Text=="Renk · Bordo") && Preview(),"temporary colour family");
            Console.WriteLine("CHECK presentation fixture / colour changes SKU / sold-out size disabled");
            shell.Close();
            await client.SignOutAsync();

            using var managerHttp = api.CreateClient();
            var manager = new StaffApiClient(managerHttp);
            var owner = await manager.SignInAsync(true,new(DemoUsers[0],Credential(0)));
            using var ownerShell = new StaffDashboard(manager,owner);
            ownerShell.Show();
            ownerShell.Size=new Size(1366,768);
            await HomeReadyAsync(ownerShell);
            Assert.True(Button(await VisibleWorkspaceAsync<WorkspaceHome>(ownerShell),"Yapay Zekâ Asistanı").Visible);
            NavigateRail(ownerShell,"Ürünler");
            var products = await VisibleWorkspaceAsync<CatalogWorkspace>(ownerShell);
            await EventuallyAsync(()=>Elements(products).OfType<CatalogPhoto>().Count(x=>x.Visible && x.Image!=null)>=6,"manager photos");
            Assert.True(Button(products,"Ürün Ekle").Visible && Button(products,"Ürün Düzenle").Visible);
            await EvidenceAsync(dir,"manager",ownerShell);
            foreach (var caption in new[]{ "Ürün Ekle","Ürün Düzenle" })
            {
                ownerShell.BeginInvoke(()=>Click(products,caption));
                await EventuallyAsync(()=>Application.OpenForms.Cast<Form>().Any(f=>f.Modal && f.Text==caption),caption);
                var editor=Application.OpenForms.Cast<Form>().Single(f=>f.Modal && f.Text==caption);
                if (caption=="Ürün Düzenle")
                    Assert.Contains(Elements(products),c=>c.Text=="SKU: "+Field<TextEdit>(editor,"SKU").Text);
                editor.Close();
                await Task.Delay(150);
            }
            ownerShell.Close();
            await manager.SignOutAsync();
            Console.WriteLine("CHECK price / paging / table / manager");
        },TimeSpan.FromMinutes(2));
        await api.StopAsync();
    }
}
