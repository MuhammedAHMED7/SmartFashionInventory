using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using DevExpress.XtraEditors;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    private sealed class EntryHandler : HttpMessageHandler
    {
        internal string State = StoreSetupState.Ready;
        internal bool Offline;
        internal readonly TaskCompletionSource Start = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            await Start.Task.WaitAsync(stop);
            if (Offline) throw new HttpRequestException();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = request.RequestUri!.AbsolutePath switch
                {
                    ServiceHealth.ReadyPath => JsonContent.Create(new ServiceHealth(ServiceHealth.Healthy)),
                    "/api/v1/store/status" => JsonContent.Create(new StoreStatus(State)),
                    "/api/v1/store/brand" => JsonContent.Create(new StoreBrand("Fashion",null)),
                    _ => throw new InvalidOperationException("Unexpected route")
                }
            };
        }
    }

    [InteractiveWinFormsFact]
    public async Task EntryStudioAdaptsToThemesMotionAndReadiness()
    {
        var directory = Environment.GetEnvironmentVariable("SFI_ENTRY_EVIDENCE");
        await RunOnDesktopAsync(async () =>
        {
            var temporary = Path.Combine(Path.GetTempPath(),"sfi-entry-"+Guid.NewGuid().ToString("N"));
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(temporary));
            using var handler = new EntryHandler();
            using var http = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:7147") };
            var client = new StaffApiClient(http);
            using var window = new ServerConnectionForm(new DesktopApiClient(http),client);
            window.Show();
            await EventuallyAsync(()=>Elements(window).OfType<System.Windows.Forms.ProgressBar>().Any(x=>x.Visible),"loading");
            await EvidenceAsync(directory,"loading",window);
            handler.Start.SetResult();
            await EventuallyAsync(()=>Button(window,"Personel Girişi").Enabled,"ready");
            AssertReadyEntry(window);
            var scene = window.Controls.OfType<EntryScene>().Single();
            foreach (var dark in new[]{ false,true })
            {
                CrimsonTheme.Apply(dark);
                foreach (var size in new[] { new Size(1366,768),new Size(1920,1080) })
                foreach (int dpi in new[]{96,120,144})
                {
                    window.Size = new Size(size.Width*96/dpi,(size.Height-48)*96/dpi);
                    await Task.Yield();
                    AssertButtonsFit(window);
                    AssertControlsFit(window,"Personel Girişi","Yönetim Girişi","Kaydol","Şifremi Unuttum",
                        "Çıkış",dark ? "Açık temaya geç":"Koyu temaya geç");
                    if (size.Width==1366 && dpi==144) await EvidenceAsync(directory,dark?"small-dark":"small",window);
                }
                window.ClientSize = new Size(1672,940);
                await EvidenceAsync(directory,dark?"night":"day",window);
            }
            var motion = Elements(scene).OfType<SimpleButton>().SingleOrDefault(x=>x.AccessibleName=="Hareketi durdur");
            if (motion != null)
            {
                using var frame = new Bitmap(scene.Width,scene.Height);
                long Sample()
                {
                    scene.DrawToBitmap(frame,scene.ClientRectangle);
                    long sum=0;
                    for (int x=20;x<scene.Width/4;x+=9)
                    for (int y=100;y<scene.Height-50;y+=9)
                        sum+=frame.GetPixel(x,y).ToArgb();
                    return sum;
                }
                long a = Sample();
                await Task.Delay(730);
                Assert.NotEqual(a,Sample());
                motion.PerformClick();
                var b = Sample();
                await Task.Delay(500);
                Assert.Equal(b,Sample());
                motion.PerformClick();
                Console.WriteLine("Motion and pause verified on rendered frames.");
            }
            else Assert.NotNull(Field<SimpleButton>(window,"Windows hareketleri kapalı"));
            handler.Offline = true;
            await window.RefreshStoreAsync();
            Assert.True(Button(window,"Yeniden Dene").Visible);
            Assert.False(Button(window,"Personel Girişi").Visible);
            window.Size = window.MinimumSize;
            await EvidenceAsync(directory,"offline",window);
            handler.Offline = false;
            handler.State = StoreSetupState.Required;
            Click(window,"Yeniden Dene");
            await EventuallyAsync(()=>Button(window,"İlk Kurulum").Visible,"setup");
            await EvidenceAsync(directory,"setup",window);
            handler.State = StoreSetupState.Ready;
            await window.RefreshStoreAsync();
            AssertReadyEntry(window);
            window.WindowState = FormWindowState.Maximized;
            await Task.Yield();
            await EvidenceAsync(directory,"maximized",window);
            foreach (var title in new[]{"Personel Girişi","Yönetim Girişi"})
            {
                window.BeginInvoke(() => Click(window,title));
                await EventuallyAsync(()=>Application.OpenForms.OfType<StaffLoginForm>().Any(f=>f.Visible),title);
                var modal = Application.OpenForms.OfType<StaffLoginForm>().Single();
                Assert.Equal(title,modal.Text);
                Assert.True(modal.Modal);
                Assert.Equal(FormWindowState.Maximized,modal.WindowState);
                AssertButtonsFit(modal);
                await EvidenceAsync(directory,title=="Personel Girişi"?"staff-full":"owner-full",modal);
                if (title=="Personel Girişi")
                {
                    var escape = Message.Create(modal.Handle,0x100,(IntPtr)Keys.Escape,IntPtr.Zero);
                    Assert.True(modal.PreProcessMessage(ref escape));
                }
                else modal.CancelButton!.PerformClick();
                await EventuallyAsync(()=>window.Enabled && !modal.Visible,"return to entry");
            }
            window.Hide();
            foreach (bool manager in new[]{false,true})
            {
                CrimsonTheme.Apply(manager);
                using var login = new StaffLoginForm(client,manager);
                login.Show();
                var field = Field<TextEdit>(login,"Şifre");
                var toggle = Field<CheckEdit>(login,"Şifreyi göster");
                Assert.True(field.Properties.UseSystemPasswordChar);
                toggle.Checked=true;
                Assert.False(field.Properties.UseSystemPasswordChar);
                toggle.Checked=false;
                Assert.Equal(!manager,Elements(login).Any(x=>x.Text=="Kaydol"));
                await EvidenceAsync(directory,manager?"manager":"staff",login);
                login.Size = login.MinimumSize;
                Click(login,"Giriş Yap");
                Assert.Contains(Elements(login),x=>x.Text=="Kullanıcı adınızı ve şifrenizi girin.");
                AssertButtonsFit(login);
                await EvidenceAsync(directory,manager?"manager-small":"staff-small",login);
                login.Close();
            }
        });
    }

    [ShowcaseFact]
    public async Task EntryCredentialsUseExistingStaffAndOwnerRoutes()
    {
        await using var database = ShowcaseDatabase(out var runtime);
        await using var api = await TestApi.StartAsync("Development",runtime,settings:["--Gemini:ApiKey="]);
        await RunOnDesktopAsync(async () =>
        {
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))));
            foreach(var i in new[]{0,3})
            {
                using var http = api.CreateClient();
                var client = new StaffApiClient(http);
                using var login = new StaffLoginForm(client,i==0);
                login.Show();
                Field<TextEdit>(login,"Kullanıcı Adı").Text=DemoUsers[i];
                Field<TextEdit>(login,"Şifre").Text=Credential(i);
                login.AcceptButton!.PerformClick();
                await EventuallyAsync(()=>login.Profile!=null,"fixture login");
                Assert.Empty(Field<TextEdit>(login,"Şifre").Text);
                Assert.Equal(DialogResult.OK,login.DialogResult);
                await client.SignOutAsync();
                login.Close();
            }
        });
        await api.StopAsync();
    }
}
