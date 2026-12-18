using System.IO;
using System.Net;
using DevExpress.XtraEditors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [WinFormsPostgresFact("OWNER_ACCEPTANCE")]
    [Trait("Phase", "17")]
    [Trait("Area", "FirstRun")]
    [Trait("Case", "V4-T17-OWNER")]
    public async Task FirstRunCompletionHidesSetupAndSurvivesClientAndServerRestart()
    {
        var (database, runtime) = await SetupFixtureAsync("OWNER_ACCEPTANCE");
        await using var db = database;
        await using var server = await TestApi.StartAsync("Development", runtime, settings: ["--Gemini:ApiKey="]);
        using var http = server.CreateClient();
        var staff = new StaffApiClient(http);
        var evidence = Environment.GetEnvironmentVariable("SFI_PHASE17_OWNER_EVIDENCE");
        var stockBefore = await db.Stocks.SumAsync(x => x.OnHand);
        const string ownerName = "Kabul Mağaza Sahibi";
        const string username = "Acceptance.Owner";
        const string storeName = "Kabul Mağazası";
        var password = NewFixturePassword();

        Assert.Equal(StoreSetupState.Required, (await staff.StoreStatusAsync(default)).State);
        Assert.False(await db.Set<StoreAuthority>().AnyAsync());
        Assert.False(await db.Set<User>().AnyAsync(u => u.RoleId == StoreRoles.PrimaryManager));
        var code = await IssueGrantAsync(server);
        var input = new CompleteStoreSetup(code, ownerName, username, password, password, new(storeName, null, null, null));

        await RunOnDesktopAsync(async () =>
        {
            var scratch = Path.Combine(Path.GetTempPath(), "sfi-owner-acceptance-" + Guid.NewGuid().ToString("N"));
            using (DesktopAppearance.UseForTest(new DesktopAppearance(scratch)))
            using (var launch = new ServerConnectionForm(new DesktopApiClient(http), staff))
            {
                launch.Show();
                await EventuallyAsync(() => Button(launch, "İlk Kurulum") is { Visible: true, Enabled: true },
                    "first run ready before owner setup");
                Assert.False(Button(launch, "Personel Girişi").Enabled);
                Assert.False(Button(launch, "Yönetim Girişi").Enabled);
                await EvidenceAsync(evidence, "01-ilk-kurulum-hazir", launch);

                await EventuallyAsync(() => Button(launch, "Bağlantıyı Kontrol Et").Enabled &&
                    Button(launch, "İlk Kurulum").CanSelect, "initial readiness check completed");
                launch.Activate();
                _ = launch.BeginInvoke(() =>
                {
                    Console.WriteLine("V4-T17-OWNER: opening the first-run dialog.");
                    Click(launch, "İlk Kurulum");
                });
                await EventuallyAsync(() => Application.OpenForms.Cast<Form>().Any(w => w.Text == "İlk Kurulum"),
                    "first-run wizard opened from the startup button");
                Console.WriteLine("V4-T17-OWNER: first-run window opened.");
                await ClosePhase13DialogAsync("İlk Kurulum", async dialog =>
                {
                    Console.WriteLine("V4-T17-OWNER: first-run modal ready.");
                    Field<TextEdit>(dialog, "Kurulum Kodu").Text = code;
                    Click(dialog, "İleri");
                    Field<TextEdit>(dialog, "Mağaza Adı").Text = storeName;
                    Click(dialog, "İleri");
                    Field<TextEdit>(dialog, "Ad Soyad").Text = ownerName;
                    Field<TextEdit>(dialog, "Kullanıcı Adı").Text = username;
                    Field<TextEdit>(dialog, "Şifre").Text = password;
                    Field<TextEdit>(dialog, "Şifre Tekrar").Text = password;
                    Click(dialog, "İleri");
                    Click(dialog, "Kurulumu Tamamla");
                    await EventuallyAsync(() => Elements(dialog).Any(c => c.Visible &&
                        c.Text == "Mağaza kurulumu başarıyla tamamlandı."), "setup completed in wizard");
                    Assert.True(Field<TextEdit>(dialog, "Kurtarma Kodu").Properties.UseSystemPasswordChar);
                    Click(dialog, "Yönetim Girişi");
                });

                await ClosePhase13DialogAsync("Yönetim Girişi", dialog =>
                {
                    Assert.False(Button(launch, "İlk Kurulum").Visible);
                    Assert.True(Button(launch, "Personel Girişi").Enabled);
                    Assert.True(Button(launch, "Yönetim Girişi").Enabled);
                    dialog.Close();
                    return Task.CompletedTask;
                });
                await EventuallyAsync(() => Button(launch, "Bağlantıyı Kontrol Et").Enabled, "login dialog closed");
                AssertReadyEntry(launch);
                await EvidenceAsync(evidence, "02-kurulum-tamamlandi", launch);
                launch.Close();
            }

            await server.StopAsync();
            await server.RestartAsync();
            using var restartedHttp = server.CreateClient();
            var restartedStaff = new StaffApiClient(restartedHttp);
            // Create a new startup form and API client with a newly loaded local appearance.
            // Store readiness is fetched from the restarted server, rather than retained in the first form.
            using var freshAppearance = DesktopAppearance.UseForTest(new DesktopAppearance(scratch));
            using var restarted = new ServerConnectionForm(new DesktopApiClient(restartedHttp), restartedStaff);
            restarted.Show();
            await EventuallyAsync(() => Button(restarted, "Yönetim Girişi").Enabled, "ready entry after fresh startup");
            AssertReadyEntry(restarted);
            await EvidenceAsync(evidence, "03-yeniden-baslatma", restarted);
            Assert.Equal(StoreSetupState.Ready, (await restartedStaff.StoreStatusAsync(default)).State);
            Assert.Equal(HttpStatusCode.Conflict, await PostSetupAsync(restartedHttp, input));
            var failure = await Assert.ThrowsAsync<StaffFailure>(() => IssueGrantAsync(server));
            Assert.Equal("store_already_setup", failure.Code);
            var profile = await restartedStaff.SignInAsync(true, new(username, password));
            Assert.Equal(StoreRoles.PrimaryManager, profile.Role.Id);
            await restartedStaff.SignOutAsync();
        }, TimeSpan.FromMinutes(2));

        db.ChangeTracker.Clear();
        var owner = await db.Set<User>().AsNoTracking().SingleAsync(u => u.RoleId == StoreRoles.PrimaryManager);
        var authority = await db.Set<StoreAuthority>().AsNoTracking().SingleAsync();
        var grant = await db.Set<StoreSetupGrant>().AsNoTracking().SingleAsync();
        Assert.Equal(AccountStatus.Active, owner.Status);
        Assert.Equal(owner.Id, authority.ManagerUserId);
        Assert.Equal(storeName, (await db.Set<StoreSettings>().AsNoTracking().SingleAsync()).Name);
        Assert.NotNull(grant.ConsumedAt);
        Assert.Null(grant.CodeHash);
        Assert.Null(grant.ExpiresAt);
        Assert.Equal(stockBefore, await db.Stocks.SumAsync(x => x.OnHand));
    }

    private static void AssertReadyEntry(ServerConnectionForm form)
    {
        var setup = Button(form, "İlk Kurulum");
        Assert.False(setup.Visible);
        Assert.False(setup.Enabled);
        Assert.False(setup.CanSelect);
        Assert.True(Button(form, "Personel Girişi").Enabled);
        Assert.True(Button(form, "Yönetim Girişi").Enabled);
        Assert.Same(Button(form, "Personel Girişi"), form.AcceptButton);
    }
}
