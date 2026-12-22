using System.IO;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SmartFashionInventory.Api.Assistant;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.InventoryUi;
using SmartFashionInventory.OperationsUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [AcademicGeminiLiveFact]
    public async Task FreeChatWithSyntheticQuestions()
    {
        using var http=new System.Net.Http.HttpClient(new System.Net.Http.SocketsHttpHandler { AllowAutoRedirect=false,UseCookies=false })
            { BaseAddress=new Uri("https://generativelanguage.googleapis.com/"),Timeout=Timeout.InfiniteTimeSpan };
        var provider=new GeminiClient(http,new FixedOptions(new GeminiOptions
        {
            ApiKey=Environment.GetEnvironmentVariable("Gemini__ApiKey"),TimeoutSeconds=20
        }));
        var result=await provider.DiscussAsync("Lacivert gömlek ile hangi pantolon renklerini önerirsin?",null,"salesperson",
            ["products","best"],default);
        Assert.Equal("conversation",result.Topic);
        Assert.True(result.Answer.Length>35);
        Console.WriteLine("CHECK live Gemini / Turkish free-form reply / characters "+result.Answer.Length);
    }

    private sealed class StoreLiveFactAttribute : InteractiveWinFormsFactAttribute
    {
        public StoreLiveFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SFI_ACADEMIC_GEMINI_FREE_APPROVED")!="1" ||
                new[]{DemoOwner,DemoRuntime,"SFI_SHOWCASE_DATABASE","Gemini__ApiKey"}.Any(k=>string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(k))))
                Skip="Requires a dedicated university fixture and an approved free project.";
        }
    }

    [StoreLiveFact]
    public async Task StoreFreeChatOverHttps()
    {
        await using var db=ShowcaseDatabase(out var runtime);
        await using var api=await TestApi.StartAsync("Development",runtime,configure:builder=>
            builder.Configuration.AddInMemoryCollection(new Dictionary<string,string?>
            {
                ["Gemini:EnableRetailProvider"]="true",
                ["Gemini:ApiKey"]=Environment.GetEnvironmentVariable("Gemini__ApiKey"),
                ["Gemini:TimeoutSeconds"]="20"
            }));
        using var http=api.CreateClient();
        var staff=new StaffApiClient(http);
        await staff.SignInAsync(false,new(DemoUsers[3],Credential(3)));
        try
        {
            var result=await staff.RetailReportAsync(new("Satışlarımı nasıl artırabilirim?",null,null,null,null,true,null,true),false,default);
            Assert.Equal("gemini",result.Mode);
            Assert.Equal("conversation",result.Topic);
            Assert.True(result.Summary.Length>35);
            Assert.Null(result.Table);
            Console.WriteLine("CHECK authorized assistant HTTPS / Gemini / sales guidance");
        }
        finally { await staff.SignOutAsync(); }
        await api.StopAsync();
    }

    [ShowcaseFact]
    public async Task StoreExperience()
    {
        await using var db=ShowcaseDatabase(out var runtime);
        await using var api=await TestApi.StartAsync("Development",runtime,settings:["--Gemini:ApiKey="]);
        var dir=Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE");
        await RunOnDesktopAsync(async ()=>
        {
            using var pref=DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))));
            DesktopAppearance.Current.SetBrand("Fashion",null,false);
            using var http=api.CreateClient();
            var client=new StaffApiClient(http);
            var user=await client.SignInAsync(true,new(DemoUsers[0],Credential(0)));
            var raw=await db.Stocks.AsNoTracking().Select(s=>new { s.Product.StyleCode,s.Product.Size,s.Product.Color,
                s.Product.IsActive,s.OnHand,s.Reserved,s.LocationId }).ToArrayAsync();
            var models=new List<StockModel>();
            for(int n=1;;n++)
            {
                var list=await client.GetAsync<PageResult<StockModel>>("/inventory/models?pageSize=7&page="+n);
                models.AddRange(list.Items);
                if (models.Count>=list.Total || list.Items.Length==0) break;
                Assert.True(n<100);
            }
            Assert.Equal(raw.Select(x=>x.StyleCode).Distinct().Count(),models.Count);
            Assert.Equal(models.Count,models.Select(x=>x.StyleCode).Distinct().Count());
            Assert.Equal(raw.Sum(x=>x.OnHand-x.Reserved),models.Sum(x=>x.Available));
            foreach(var m in models)
            {
                var family=raw.Where(x=>x.StyleCode==m.StyleCode).ToArray();
                var available=family.Where(x=>x.IsActive&&x.OnHand>x.Reserved);
                Assert.Equal(family.Select(x=>x.Size).Distinct().Count(),m.SizeCount);
                Assert.Equal(family.Select(x=>x.Color).Distinct().Count(),m.ColorCount);
                Assert.Equal(available.Select(x=>x.Size).Distinct().Count(),m.SizesInStock);
                Assert.Equal(available.Select(x=>x.Color).Distinct().Count(),m.ColorsInStock);
            }
            Console.WriteLine($"CHECK {raw.Length} balances / {models.Count} styles / sizes / colors / counts");
            async Task<RetailAnswer> Ask(string question,string? previous=null,FitContext? fit=null)=>
                await client.RetailReportAsync(new(question,null,null,null,null,false,fit,true,null,previous),false,default);
            var plan=await Ask("ne yapmalıyım");
            Assert.Equal("performance",plan.Topic);
            Assert.Equal("profit",(await Ask("Bu ay toplam gelir nedir?")).Topic);
            var slow=await Ask("Yavaş hareket konusu hakkında");
            Assert.Equal("slow",slow.Topic);
            Assert.DoesNotContain("hareket defteri",slow.Source);
            var best=await Ask("Çok satan ürünler hangileri?");
            Assert.Equal("best",best.Topic);
            Assert.NotEmpty(best.Table!.Rows);
            var stock=await Ask("Erkek reyonunda kaç pantolon kaldı?");
            Assert.Equal("stock",stock.Topic);
            Assert.NotEmpty(stock.Table!.Rows);
            Assert.All(stock.Table.Rows,r=>{
                Assert.Equal("Erkek Reyonu",r.Location);
                Assert.Contains("Pantolon",r.Name);
            });
            var filtered=await Ask("En çok satan tişörtler hangileri?");
            Assert.NotEmpty(filtered.Table!.Rows);
            Assert.All(filtered.Table.Rows,r=>Assert.Contains("Tişört",r.Name));
            Assert.True(Conversation.GeneralQuestion("lacivert gömlek ile hangi pantolon renklerini önerirsin"));
            var before=await Ask("Peki geçen ay?",best.Topic);
            Assert.Equal("best",before.Topic);
            Assert.True(before.To<best.From);
            var fit=await Ask("160 cm boyum 60 kiloyum hangi beden olur?");
            var pants=await Ask("pantolun",fit:fit.Fit);
            Assert.Equal("Pantolon",pants.Fit!.Garment);
            Assert.Contains("160 cm",pants.Summary);
            Assert.False(Conversation.CanShare("e-posta test@example.invalid"));
            Assert.False(Conversation.CanShare("şifrem ne"));
            Console.WriteLine("CHECK free chat fallback / management / best / slow / followup / fit");
            using var shell=new StaffDashboard(client,user);
            shell.Show();
            shell.Size=new Size(1366,768);
            await HomeReadyAsync(shell);
            await Task.Delay(350);
            await EvidenceAsync(dir,"management-day",shell);
            Click(shell,"Tüm göstergeler");
            Assert.Contains(Elements(shell),c=>c.Visible && c.AccessibleName=="Aktif SKU");
            Click(shell,"Özet görünüm");
            Click(shell,"Mağaza");
            await EventuallyAsync(()=>Elements(shell).Any(x=>x.Visible&&x.Text=="Vitrin güncel."),"storefront");
            foreach (var department in new[]{"Erkek","Kadın","Çocuk"})
                Assert.Contains(Elements(shell),c=>c.Visible && c is HomeAction && c.Text.StartsWith(department+" Akademi"));
            await EvidenceAsync(dir,"store-day",shell);
            KeyButton(shell,"Koyu temaya geç").PerformClick();
            await EvidenceAsync(dir,"store-night",shell);
            shell.Size=new Size(1920,1080);
            await Task.Delay(350);
            await EvidenceAsync(dir,"store-wide",shell);
            shell.Size=new Size(1366,768);
            Click(shell,"Erkek Koleksiyonu");
            var catalog=await VisibleWorkspaceAsync<CatalogWorkspace>(shell);
            await EventuallyAsync(()=>Elements(catalog).OfType<GridControl>().Any(g=>g.DataSource is CatalogProduct[] {Length:>0} data &&
                data.All(x=>x.Category=="Erkek") && data.Select(x=>x.StyleCode).Distinct().Count()==data.Length),"department");
            NavigateRail(shell,"Ana Sayfa");
            Click(shell,"Yönetim");
            await HomeReadyAsync(shell);
            await EvidenceAsync(dir,"management-night",shell);
            var workspace=await VisibleWorkspaceAsync<WorkspaceHome>(shell);
            Click(workspace,"Sohbet");
            var chat=await VisibleWorkspaceAsync<RetailAssistantForm>(shell);
            await EventuallyAsync(()=>Button(chat,"Gönder").Enabled,"chat ready");
            Field<MemoEdit>(chat,"Asistan Sorusu").Text="Yavaş hareket konusu hakkında";
            Click(chat,"Gönder");
            await EventuallyAsync(()=>Field<RichTextBox>(chat,"Asistan Konuşması").Text.Contains("SKU"),"slow chat");
            await EvidenceAsync(dir,"assistant",shell);
            NavigateRail(shell,"Stok Yönetimi");
            var inventory=await VisibleWorkspaceAsync<CatalogWorkspace>(shell);
            await EventuallyAsync(()=>Elements(inventory).OfType<GridControl>().Any(g=>g.Visible&&g.DataSource is StockModel[] {Length:>0}),"models");
            await Task.Delay(900);
            await EvidenceAsync(dir,"models",shell);
            Click(inventory,"Beden ve konumları aç");
            await EventuallyAsync(()=>Elements(inventory).OfType<GridControl>().Any(g=>g.Visible&&g.DataSource is StockRow[] {Length:>0}),"detail");
            var variants=Elements(inventory).OfType<GridControl>().Single(g=>g.Visible);
            var rows=(StockRow[])variants.DataSource;
            Assert.Equal(models[0].Available,rows.Sum(x=>(long)x.Available));
            await EvidenceAsync(dir,"breakdown",shell);
            shell.Close();
            await client.SignOutAsync();
            using var staffHttp=api.CreateClient();
            var staff=new StaffApiClient(staffHttp);
            var seller=await staff.SignInAsync(false,new(DemoUsers[3],Credential(3)));
            await Assert.ThrowsAsync<StaffApiException>(()=>staff.GetAsync<PageResult<StockModel>>("/inventory/models?locationId=2147483647"));
            await Assert.ThrowsAsync<StaffApiException>(()=>staff.RetailReportAsync(new("kâr",null,null,null,null,false,null,true),false,default));
            var ranking=await staff.RetailReportAsync(new("En çok satılan ürünler",null,null,null,null,false,null,true),false,default);
            Assert.Equal("best",ranking.Topic);
            using var sellerPanel=new StaffDashboard(staff,seller);
            sellerPanel.Show();
            await HomeReadyAsync(sellerPanel);
            Assert.DoesNotContain(Elements(sellerPanel),x=>x.Text=="Yönetim");
            Click(sellerPanel,"Mağaza");
            await EventuallyAsync(()=>Elements(sellerPanel).Any(x=>x.Visible&&x.Text=="Vitrin güncel."),"staff storefront");
            sellerPanel.Close();
            await staff.SignOutAsync();
            Console.WriteLine("CHECK shared storefront / manager isolation / stock drilldown");
        },TimeSpan.FromMinutes(2));
        await api.StopAsync();
    }
}
