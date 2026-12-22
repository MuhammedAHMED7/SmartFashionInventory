using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Net;
using System.Net.Http;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Assistant;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.InventoryUi;
using SmartFashionInventory.OperationsUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    private const string FitQuery = "Benim boyum 185 cm ve kilom 80 kg. Benim için hangi beden uygun gelir?";
    private const string CustomerFit = "Benim boyum 160 ve 60kiloyum bana hangi beden uyummlu olur";

    [Theory]
    [InlineData("pantolun", "Pantolon", true)]
    [InlineData("Pantalon için", "Pantolon", true)]
    [InlineData("bol pantolun", "Bol Pantolon", true)]
    [InlineData("kot pantolon", "Kot Pantolon", true)]
    [InlineData("sort", "Şort", true)]
    [InlineData("Eşofman altı", "Eşofman Altı", true)]
    [InlineData("T-shirt", "Tişört", false)]
    [InlineData("sweatshirt", "Sweatshirt", false)]
    [InlineData("tshirt", "Tişört", false)]
    [InlineData("Kapusonlu sweatshirt", "Kapüşonlu Sweatshirt", false)]
    [InlineData("gomlek", "Gömlek", false)]
    public void GarmentReply(string reply, string garment, bool lower)
    {
        Assert.Equal("guide", RetailTopics.Match(CustomerFit)?.Code);
        var prior = FitConversation.Parse(RetailTopics.Normalize(CustomerFit), null);
        var text = RetailTopics.Normalize(reply);
        Assert.True(FitConversation.FollowUp(text));
        var fit = FitConversation.Parse(text, prior);
        Assert.Equal(new FitContext(160,60,garment),fit);
        Assert.Equal(lower,FitConversation.IsLower(garment));
        Assert.Equal(fit with { Waist = 74 }, FitConversation.Parse("bel çevrem 74 cm",fit));
    }

    [Theory]
    [InlineData(FitQuery, "guide")]
    [InlineData("185 cm boyum ve 80 kg kilom var. Hangi beden bana uygun?", "guide")]
    [InlineData("Bu ay toplam gelir nedir?", "profit")]
    [InlineData("Beden ve renk performansı", "mix")]
    public void CorrectionIntent(string question, string expected) => Assert.Equal(expected, RetailTopics.Match(question)?.Code);

    [ShowcaseFact]
    public async Task CorrectionProductLifecycle()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        await using var server = await TestApi.StartAsync("Development", runtime, settings: ["--Gemini:ApiKey="]);
        using var http = server.CreateClient();
        var client = new StaffApiClient(http);
        await client.SignInAsync(true, new(DemoUsers[0], Credential(0)));
        var options = await client.GetAsync<CatalogOptions>("/catalog/options");
        var name = "TEST-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var model = new SaveCatalogProduct(name, name, "Akademi Test", null, options.Categories.First().Id, options.Brands.First().Id,
            "Gömlek", options.Sizes[0].Id, options.Colors[0].Id, null, 45000, null, 24000);
        const string path = "/catalog/variants";
        var item = await client.PostAsync<CatalogProduct>(path, model);
        string url = $"{path}/{item.Id}";
        Assert.Equal(24000, (await client.GetAsync<CatalogCost>(url + "/cost")).Kurus);
        var originals = await db.Set<ProductImage>().OrderBy(x => x.ProductId).Take(9).ToArrayAsync();
        item = await client.CommandAsync<CatalogProduct>(HttpMethod.Put, url,
            model with { Name = "Düzenlenen", ExpectedVersion = item.Version, Image = originals[0].Png });
        Assert.True(item.HasImage);
        Assert.Equal("Düzenlenen", item.Name);
        var variant = await client.PostAsync<CatalogProduct>(path, model with { Sku = name+"-V", SizeId = options.Sizes[1].Id });
        variant = await client.CommandAsync<CatalogProduct>(HttpMethod.Put, path + "/" + variant.Id,
            model with { Sku = variant.Sku, SizeId = options.Sizes[1].Id, ExpectedVersion = variant.Version, SalePriceKurus = 48500 });
        Assert.Equal(48500, variant.SalePriceKurus);
        await client.SendAsync(HttpMethod.Delete, $"{path}/{variant.Id}?version={variant.Version}", new {});
        await client.SendAsync(HttpMethod.Put, url + "/image", new ProductImagePayload(originals[8].Png));
        await server.StopAsync();
        await server.RestartAsync();
        await client.SignInAsync(true, new(DemoUsers[0], Credential(0)));
        var photo = await client.GetAsync<ProductImagePayload>(url + "/image");
        Assert.True(photo.Png.SequenceEqual(originals[8].Png));
        item = await client.GetAsync<CatalogProduct>(url);
        await client.SendAsync(HttpMethod.Delete, url + "/image?version=" + item.Version, new {});
        item = await client.GetAsync<CatalogProduct>(url);
        Assert.False(item.HasImage);
        item = await client.CommandAsync<CatalogProduct>(HttpMethod.Put, url + "/status", new SetCatalogStatus(false, item.Version));
        Assert.False(item.Active);
        item = await client.CommandAsync<CatalogProduct>(HttpMethod.Put, url + "/status", new SetCatalogStatus(true, item.Version));
        Assert.True(item.Active);
        await client.SendAsync(HttpMethod.Delete, url + "?version=" + item.Version, new {});
        Assert.False(await db.Products.AnyAsync(x => x.StyleCode == name));
        var used = await client.GetAsync<CatalogProduct>(path + "/" + originals[0].ProductId);
        var blocked = await Assert.ThrowsAsync<StaffApiException>(() => client.SendAsync(HttpMethod.Delete,
            $"{path}/{used.Id}?version={used.Version}", new {}));
        Assert.Equal(HttpStatusCode.Conflict, blocked.Status);
        await client.SignOutAsync();
        await client.SignInAsync(false, new(DemoUsers[3], Credential(3)));
        var denied = await Assert.ThrowsAsync<StaffApiException>(() => client.SendAsync(HttpMethod.Delete,
            $"{path}/{used.Id}/image?version={used.Version}", new {}));
        Assert.Equal(HttpStatusCode.Forbidden, denied.Status);
        await client.SignOutAsync();
        await server.StopAsync();
    }

    [ShowcaseFact]
    public async Task CorrectionWindows()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        var gallery = Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE");
        await using var server = await TestApi.StartAsync("Development", runtime, settings: ["--Gemini:ApiKey="]);
        await RunOnDesktopAsync(async () =>
        {
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))));
            foreach (int i in new[] { 0, 3 })
            {
                using var http = server.CreateClient();
                var client = new StaffApiClient(http);
                var profile = await client.SignInAsync(i == 0, new(DemoUsers[i], Credential(i)));
                using var window = new StaffDashboard(client, profile);
                window.Show();
                window.Size = new Size(1366,768);
                await HomeReadyAsync(window);
                if (i == 0)
                {
                    var data = await client.GetAsync<OperationsDashboard>("/reports/dashboard");
                    long Value(string label) => data.Metrics.Single(m => m.Label == label).Value;
                    var today = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "Europe/Istanbul");
                    var start = new DateTimeOffset(today.Year,today.Month,1,0,0,0,today.Offset).ToUniversalTime();
                    var gross = await db.Set<RegisterSale>().Where(x => x.At >= start).SumAsync(x => x.GrossKurus);
                    var returns = await db.Set<SaleRefund>().Where(x => x.Status == RefundState.Approved && x.UpdatedAt >= start)
                        .SelectMany(x => x.Lines).SumAsync(x => x.Quantity * x.SaleLine.UnitKurus);
                    Assert.Equal(gross, Value("Brüt Satış"));
                    Assert.Equal(returns, Value("İade Tutarı"));
                    Assert.Equal(gross-returns, Value("Net Satış"));
                    Assert.Equal(await db.Stocks.SumAsync(x => (long)x.OnHand), Value("Mevcut Stok"));
                    Assert.Equal(await db.Stocks.SumAsync(x => (long)x.Reserved), Value("Rezerve Stok"));
                    Assert.Equal(Value("Mevcut Stok")-Value("Rezerve Stok"), Value("Kullanılabilir Stok"));
                    await EvidenceAsync(gallery, "dashboard", window);
                    foreach (var title in new[] {"Satışlar","İade İşlemleri"})
                    {
                        NavigateRail(window,title);
                        await EventuallyAsync(() => Elements(window).OfType<GridControl>().Any(g => g.Visible && g.MainView is GridView v && v.RowCount>0),title);
                        await EvidenceAsync(gallery, title=="Satışlar" ? "sales" : "returns",window);
                    }
                    NavigateRail(window,"Ürünler");
                    var catalog = await VisibleWorkspaceAsync<CatalogWorkspace>(window);
                    await SwitchToProductTableAsync(window);
                    await EventuallyAsync(() => Elements(catalog).OfType<GridControl>().Any(g => g.Visible && g.DataSource is CatalogProduct[] {Length:>2}),"grid");
                    var grid = Elements(catalog).OfType<GridControl>().First(g=>g.Visible && g.DataSource is CatalogProduct[]);
                    Field<SimpleButton>(catalog,"Erkek kategorisi").PerformClick();
                    await EventuallyAsync(() => grid.DataSource is CatalogProduct[] rows && rows.Length > 0 &&
                        rows.All(r => r.Category == "Erkek"), "men's department");
                    var visible = (CatalogProduct[])grid.DataSource;
                    var types = await db.Products.Where(p=>p.Category.Name=="Erkek" && p.IsActive)
                        .Select(p=>p.ProductType).Distinct().CountAsync();
                    Assert.Equal(types, visible.Take(types).Select(p=>p.ProductType).Distinct().Count());
                    var view = (GridView)grid.MainView;
                    await EventuallyAsync(() =>
                    {
                        window.Activate();
                        return grid.CanFocus && grid.Focus() && grid.ContainsFocus;
                    }, "catalog focus");
                    view.FocusedRowHandle = 0;
                    Assert.True(grid.ContainsFocus);
                    SendKeys.SendWait("{DOWN}");
                    await EventuallyAsync(() => view.FocusedRowHandle==1,"keyboard");
                    var toggle = Field<SimpleButton>(catalog,"Ürün görünümünü değiştir");
                    foreach (var dark in new[] { false,true })
                    {
                        CrimsonTheme.Apply(dark);
                        await EvidenceAsync(gallery, dark ? "table-dark" : "table",window);
                        toggle.PerformClick();
                        await EventuallyAsync(()=> Elements(catalog).OfType<PictureEdit>().Count(x=>x.Visible && x.Image!=null)>=3,"photos");
                        var cards = Elements(catalog).OfType<ProductCards>().Single();
                        var product = ((CatalogProduct[])grid.DataSource)[dark ? 1 : 2];
                        var card = cards.Controls.Cast<Control>().First(x => x.AccessibleName == product.Name && Elements(x).Any(y=>y.Text.Contains(product.Sku)));
                        var photo = Elements(card).OfType<PictureEdit>().Single();
                        typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
                            .Invoke(photo,[EventArgs.Empty]);
                        Assert.Equal(product.Id, ((CatalogProduct)view.GetFocusedRow()).Id);
                        await EvidenceAsync(gallery, dark ? "cards-dark" : "cards",window);
                        toggle.PerformClick();
                        Assert.Equal(product.Id, ((CatalogProduct)view.GetFocusedRow()).Id);
                    }
                    CrimsonTheme.Apply(false);
                }
                NavigateRail(window,"Yapay Zekâ Asistanı");
                var chat = await VisibleWorkspaceAsync<RetailAssistantForm>(window);
                await EventuallyAsync(()=>Button(chat,"Gönder").Enabled,"ready");
                var editor = Field<MemoEdit>(chat,"Asistan Sorusu");
                async Task<string> Ask(string input)
                {
                    editor.Text = input;
                    Click(chat,"Gönder");
                    await EventuallyAsync(()=>editor.Text.Length==0 && Button(chat,"Yanıtı Kopyala").Enabled,"answer");
                    return Field<RichTextBox>(chat,"Asistan Konuşması").Text;
                }
                Assert.Contains("Hangi tür",await Ask(FitQuery));
                var reply = await Ask("Gömlek.");
                Assert.Contains("185 cm ve 80 kg",reply);
                Assert.DoesNotContain("Brüt",reply);
                Assert.False(Button(chat,"PDF Olarak Kaydet").Enabled);
                await EvidenceAsync(gallery,"fit-"+i,window);
                Click(chat,"Yeni Sohbet");
                Assert.DoesNotContain("185 cm",await Ask("Gömlek."));
                if(i==3)
                {
                    Click(chat,"Yeni Sohbet");
                    Assert.Contains("Hangi tür",await Ask(CustomerFit));
                    var trousers = await Ask("pantolun");
                    Assert.Contains("160 cm ve 60 kg için pantolon",trousers);
                    Assert.Contains("Bel çevrenizi",trousers);
                    Assert.DoesNotContain("Hangi konuyu inceleyelim",trousers);
                    Assert.False(Button(chat,"PDF Olarak Kaydet").Enabled);
                    await EvidenceAsync(gallery,"trousers",window);
                    Assert.Contains("Ölçünüzü markanın beden tablosuyla",await Ask("Bel çevrem 74 cm"));
                }
                if(i==0)
                {
                    await Ask("Bu ay en çok hangi ürünler satıldı?");
                    Assert.True(Button(chat,"PDF Olarak Kaydet").Enabled);
                    await EvidenceAsync(gallery,"report",window);
                    Assert.Contains("PostgreSQL",await Ask("Depodaki eksik ürünleri analiz et."));
                }
                window.Close();
                await client.SignOutAsync();
            }
        }, TimeSpan.FromMinutes(3));
        await server.StopAsync();
    }

    [ShowcaseFact]
    public async Task FittingOutageUsesLocalAdvice()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        var down = new RetailProviderFixture { Offline = true };
        await using var api = await TestApi.StartAsync("Development", runtime, configure: builder =>
        {
            builder.Configuration.AddInMemoryCollection(new Dictionary<string,string?>
            {
                ["Gemini:ApiKey"] = Guid.NewGuid().ToString("N"), ["Gemini:EnableRetailProvider"] = "true"
            });
            builder.Services.AddHttpClient(GeminiClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => down);
        });
        using var http = api.CreateClient();
        var client = new StaffApiClient(http);
        await client.SignInAsync(true,new(DemoUsers[0],Credential(0)));
        var result = await client.RetailReportAsync(new(FitQuery+" Gömlek.",null,null,null,null,true),false,default);
        Assert.Equal(1,down.Calls);
        Assert.Equal("offline",result.Mode);
        Assert.Contains("yaklaşık",result.Summary);
        Assert.Null(result.Table);
        await client.SignOutAsync();
        await api.StopAsync();
    }

    [ShowcaseLiveFact]
    public async Task FittingLiveConversation()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        await using var api = await TestApi.StartAsync("Development",runtime,settings:["--AcademicLocalOnly=true"]);
        using var http = api.CreateClient();
        http.Timeout = TimeSpan.FromSeconds(26);
        var client = new StaffApiClient(http);
        var owner = await client.SignInAsync(true,new(DemoUsers[0],Credential(0)));
        await RunOnDesktopAsync(async () =>
        {
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))));
            using var chat = new RetailAssistantForm(client,owner,null);
            chat.Show();
            await EventuallyAsync(()=>Button(chat,"Gönder").Enabled,"ready");
            Assert.True(Field<CheckEdit>(chat,"Gemini ile önerileri sırala").Checked);
            var editor = Field<MemoEdit>(chat,"Asistan Sorusu");
            foreach(var q in new[]{ FitQuery, "Gömlek." })
            {
                editor.Text = q;
                Click(chat,"Gönder");
                for (int tick=0;tick<260 && !Button(chat,"Gönder").Enabled;tick++) await Task.Delay(100);
                Assert.Empty(editor.Text);
                Assert.False(Button(chat,"PDF Olarak Kaydet").Enabled);
            }
            await EvidenceAsync(Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE"),"live",chat);
            Assert.Contains(Elements(chat),c=>c.Visible && c.Text=="Gemini AI");
            Assert.Contains("185 cm ve 80 kg",Field<RichTextBox>(chat,"Asistan Konuşması").Text);
            chat.Close();
        },TimeSpan.FromMinutes(2));
        await client.SignOutAsync();
        await api.StopAsync();
    }
}
