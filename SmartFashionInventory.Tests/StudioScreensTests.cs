using System.IO;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.InventoryUi;
using DevExpress.XtraGrid;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.SalesUi;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [ShowcaseFact]
    public async Task StudioScreens()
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
            async Task Capture(string name,Form window)
            {
                foreach(var night in new[]{false,true})
                {
                    CrimsonTheme.Apply(night);
                    await Task.Delay(155);
                    Assert.DoesNotContain(Elements(window), x=>x.Visible && x.Text.Contains("Sunucuda beklenmeyen"));
                    await EvidenceAsync(dir,"studio-"+name+(night?"-night":"-day"),window);
                }
                Console.WriteLine("CHECK studio "+name);
            }
            foreach(var index in new[]{0,3,4})
            {
                var user=await client.SignInAsync(index==0,new(DemoUsers[index],Credential(index)));
                using var shell=new StaffDashboard(client,user);
                shell.Show();
                shell.Size=new Size(1366,768);
                await HomeReadyAsync(shell);
                await Task.Delay(450);
                await Capture("home"+index,shell);
                if(index==0)
                {
                    var pages=Elements(shell).OfType<SimpleButton>().Select(b=>b.Tag).OfType<string>().ToArray();
                    Assert.Contains("Onay Merkezi",pages);
                    foreach(var page in pages.Where(x=>x!="Ana Sayfa"))
                    {
                        Console.WriteLine("VISIT "+page);
                        NavigateRail(shell,page);
                        await Task.Delay(page=="Ürünler"?2250:1080);
                        Assert.Equal(page,shell.ActivePage);
                        await Capture(page,shell);
                    }
                    KeyButton(shell,"Hesap").PerformClick();
                    Assert.Equal("Hesap",shell.ActivePage);
                    await Capture("profile",shell);
                    foreach(var category in new[]{"Çocuk","Kadın","Erkek"})
                    {
                        NavigateRail(shell,"Ana Sayfa");
                        Click(shell,"Mağaza");
                        await EventuallyAsync(()=>Elements(shell).Any(x=>x.Visible && x.Text=="Vitrin güncel."),"storefront");
                        await Task.Delay(460);
                        if(category=="Çocuk") await Capture("shop",shell);
                        Click(shell,category+" Koleksiyonu");
                        await EventuallyAsync(()=>Elements(shell).OfType<CollectionBanner>().Any(x=>x.Visible && x.Text.StartsWith(category)),"collection "+category);
                        await Task.Delay(500);
                        await Capture(category,shell);
                    }
                    shell.BeginInvoke(()=>KeyButton(shell,"Çıkış Yap").PerformClick());
                    await EventuallyAsync(()=>Application.OpenForms.Cast<Form>().Any(f=>f.Text=="Oturumu kapat"),"exit");
                    var confirm=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="Oturumu kapat");
                    await Capture("exit",confirm);
                    Click(confirm,"Vazgeç");
                    Assert.True(shell.Visible);
                }
                else
                {
                    Assert.DoesNotContain(Elements(shell),x=>Equals(x.Tag,"Onay Merkezi"));
                    NavigateRail(shell,index==3?"Satışlar":"Kasa");
                    await Task.Delay(700);
                    await Capture("sales"+index,shell);
                    if(index==3)
                    {
                        var sites=await client.GetAsync<WorkLocation[]>("/sales/requests/locations");
                        using var guide=new SizeGuideForm(client,sites,null);
                        guide.Show(shell);
                        await Task.Delay(600);
                        await Capture("guide",guide);
                        guide.Close();

                    }
                }
                shell.Close();
                await client.SignOutAsync();
            }
        },TimeSpan.FromMinutes(4));
        await api.StopAsync();
    }

    [ShowcaseFact]
    public async Task StudioBasket()
    {
        await using var db=ShowcaseDatabase(out var runtime);
        await using var api=await TestApi.StartAsync("Development",runtime,settings:["--Gemini:ApiKey="]);
        var dir=Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE");
        await RunOnDesktopAsync(async ()=>
        {
            using var pref=DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))));
            using var http=api.CreateClient();
            var client=new StaffApiClient(http);
            await client.SignInAsync(false,new(DemoUsers[3],Credential(3)));
            var sites=await client.GetAsync<WorkLocation[]>("/sales/requests/locations");
            using var cart=new SaleCartForm(client,sites,null,showCollection:true);
            cart.Show();
            await EventuallyAsync(()=>Elements(cart).OfType<ProductCards>().Any(c=>c.Controls.Count>=2),"sale cards");
            var tile=Elements(cart).OfType<ProductCards>().Single().Controls[0];
            var click=typeof(Control).GetMethod("OnClick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
            click.Invoke(tile,[EventArgs.Empty]);
            await EventuallyAsync(()=>Field<ComboBoxEdit>(cart,"Ürün / Beden / Renk").SelectedIndex>=0,"pick sale item");
            var list=Field<GridControl>(cart,"Sepet");
            Assert.Empty((Array)list.DataSource);
            Click(cart,"Sepete Ekle / Güncelle");
            Assert.Single((Array)list.DataSource);
            await Task.Delay(900);
            foreach(var night in new[]{false,true})
            {
                CrimsonTheme.Apply(night);
                await Task.Delay(250);
                var view=(DevExpress.XtraGrid.Views.Grid.GridView)list.MainView;
                Assert.True(list.Right<=list.Parent!.ClientSize.Width,$"Cart grid right {list.Right} / {list.Parent.ClientSize.Width}");
                Assert.True(view.Columns["Total"].Visible && view.Columns["UnitPrice"].Visible);
                Assert.NotEmpty(view.GetRowCellDisplayText(0,"Total"));
                await EvidenceAsync(dir,"studio-basket"+(night?"-night":"-day"),cart);
            }
            cart.Close();
            await client.SignOutAsync();
        },TimeSpan.FromMinutes(1));
        await api.StopAsync();
    }
}
