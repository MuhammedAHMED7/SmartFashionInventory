using System.IO;
using System.Net;
using System.Net.Http;
using SmartFashionInventory.Configuration;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraTab;
using Microsoft.EntityFrameworkCore;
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
    private static readonly string[] ShowcaseQuestions = ["Bu ay en çok hangi ürünler satıldı?", "Bekleyen personel başvurularını özetle.",
        "En az satılan ürünler hangileri?", "Bu reyondaki mevcut ürünleri ve renkleri göster.", "Satış fişlerini özetle.",
        "Depodaki eksik ürünleri analiz et.", "Hangi ürünleri yeniden sipariş etmeliyiz?"];

    [ShowcaseFact, Trait("Area", "Refinement")]
    public async Task ReviewUniversityScreens()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        var gallery = Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE");
        var capture = Environment.GetEnvironmentVariable("SFI_SHOWCASE_GALLERY") == "1";
        await using var api = await TestApi.StartAsync("Development", runtime, settings: ["--Gemini:ApiKey=", "--AcademicLocalOnly=true"]);
        await RunOnDesktopAsync(async () =>
        {
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
            using var http = api.CreateClient();
            var client = new StaffApiClient(http);
            using var welcome = new ServerConnectionForm(new DesktopApiClient(http), client);
            welcome.Show();
            await EventuallyAsync(() => Button(welcome, "Personel Girişi").Enabled, "welcome");
            Assert.False(Button(welcome, "İlk Kurulum").Visible);
            Assert.True(Button(welcome, "Yönetim Girişi").Enabled);
            Assert.DoesNotContain(Elements(welcome), x => x.Visible && (x.Text.Contains("Bağlantı") || x.Text.Contains("localhost")));
            foreach (var dark in new[] { false, true })
            {
                CrimsonTheme.Apply(dark);
                welcome.Size = dark ? new Size(1366, 720) : new Size(1000, 600);
                await EvidenceAsync(gallery, dark ? "welcome-dark" : "welcome", welcome);
                AssertButtonsFit(welcome);
            }
            await api.StopAsync();
            await welcome.RefreshStoreAsync();
            Assert.True(Button(welcome, "Yeniden Dene").Visible);
            Assert.False(Button(welcome, "İlk Kurulum").Visible);
            Assert.False(Button(welcome, "Personel Girişi").Enabled);
            Assert.Contains(Elements(welcome), c => c.Visible && c.Text == "Mağazaya şu anda ulaşılamıyor. Lütfen tekrar deneyin.");
            await EvidenceAsync(gallery, "offline", welcome);
            await api.RestartAsync();
            await EventuallyAsync(() => Button(welcome, "Personel Girişi").Enabled, "automatic recovery");
            Assert.False(Button(welcome, "İlk Kurulum").Visible);
            Assert.True(Button(welcome, "Yönetim Girişi").Enabled);
            welcome.Hide();
            CrimsonTheme.Apply(false);
            if (capture)
            {
                foreach (var management in new[] { true, false })
                {
                    using var login = new StaffLoginForm(client, management);
                    login.Show();
                    await EvidenceAsync(gallery, management ? "owner" : "staff", login);
                    login.Close();
                }
                using var appearanceDialog = new AppearanceForm();
                appearanceDialog.Show();
                await EvidenceAsync(gallery, "appearance", appearanceDialog);
                appearanceDialog.Close();
                using var registration = new StaffRegistrationForm(client, await client.RegistrationOptionsAsync());
                registration.Show();
                await EvidenceAsync(gallery, "registration", registration);
                registration.Close();
            }
            for (int i = 0; i < DemoUsers.Length; i++)
            {
                using var channel = api.CreateClient();
                var actor = new StaffApiClient(channel);
                var profile = await actor.SignInAsync(i == 0, new(DemoUsers[i], Credential(i)));
                Assert.Equal(i + 1, profile.Role.Id);
                using var window = new StaffDashboard(actor, profile);
                window.Show();
                await HomeReadyAsync(window);
                window.Size = new Size(1366, 768);
                Assert.Equal(new Size(1366, 768), window.Size);
                var pages = Elements(window).OfType<SimpleButton>().Where(b => b.Tag is string)
                    .Select(b => (string)b.Tag!).ToArray();
                Assert.Equal(i == 0, pages.Contains("Onay Merkezi"));
                if (capture)
                {
                    foreach (var title in pages.Where(x => x is not ("Yapay Zekâ Asistanı" or "Ayarlar")))
                    {
                        Console.WriteLine($"VISIT {i + 1} {title}");
                        NavigateRail(window, title);
                        await Task.Delay(650);
                        if (title == "Ürünler")
                            await EventuallyAsync(() => Elements(window).OfType<GridControl>().Any(g => g.Visible && g.DataSource is CatalogProduct[] { Length: > 0 }), "products");
                        Assert.DoesNotContain(Elements(window), x => x.Visible && x.Text.Contains("Sunucuda beklenmeyen"));
                        Assert.Equal(title, window.ActivePage);
                        await EvidenceAsync(gallery, $"{i + 1}-{title}", window);
                    }
                }
                if (i == 0)
                {
                    NavigateRail(window, "Ürünler");
                    var catalog = await VisibleWorkspaceAsync<CatalogWorkspace>(window);
                    await SwitchToProductTableAsync(window);
                    await EventuallyAsync(() => Elements(catalog).OfType<SimpleButton>().Any(b => b.Enabled && b.Text.StartsWith("Kadın ")), "category cards");
                    var women = Field<SimpleButton>(catalog, "Kadın kategorisi");
                    Assert.Contains("20 ürün", women.Text);
                    women.PerformClick();
                    await EventuallyAsync(() => Field<ComboBoxEdit>(catalog, "Alt kategori").Enabled, "category selected");
                    var types = Field<ComboBoxEdit>(catalog, "Alt kategori");
                    Assert.Contains("Elbise", types.Properties.Items.Cast<string>());
                    types.SelectedIndex = types.Properties.Items.IndexOf("Elbise");
                    Field<TextEdit>(catalog, "En az ₺").Text = "400";
                    Click(catalog, "Ara / Filtrele");
                    await EventuallyAsync(() => Elements(catalog).OfType<GridControl>().Any(g => g.Visible &&
                        g.DataSource is CatalogProduct[] { Length: 9 } items && items.All(x => x.ProductType == "Elbise" && x.SalePriceKurus >= 40000)), "price and subcategory");
                    Field<SimpleButton>(catalog, "Ürün görünümünü değiştir").PerformClick();
                    await EventuallyAsync(() => Elements(catalog).OfType<PictureEdit>().Count(p => p.Visible && p.Image != null) >= 3, "category photos");
                    await EvidenceAsync(gallery, "collection", window);
                    CrimsonTheme.Apply(true);
                    await EvidenceAsync(gallery, "collection-dark", window);
                    CrimsonTheme.Apply(false);
                    NavigateRail(window, "Onay Merkezi");
                    var center = await VisibleWorkspaceAsync<ApprovalCenter>(window);
                    var tabs = Elements(center).OfType<XtraTabControl>().Single();
                    for (var tab = 0; tab < 4; tab++)
                    {
                        tabs.SelectedTabPageIndex = tab;
                        await EventuallyAsync(() => Elements(center).OfType<GridControl>().Any(grid => grid.Visible && grid.DataSource is ApprovalRow[] { Length: > 0 }), "history tab " + tab);
                        await EvidenceAsync(gallery, $"history-{tab}", window);
                    }
                }
                NavigateRail(window, "Yapay Zekâ Asistanı");
                var chat = await VisibleWorkspaceAsync<RetailAssistantForm>(window);
                await EventuallyAsync(() => Button(chat, "Gönder").Enabled, "assistant loaded");
                var editor = Field<MemoEdit>(chat, "Asistan Sorusu");
                Assert.Empty(editor.Text);
                editor.Focus();
                editor.Text = "abcç";
                var topics = Field<ComboBoxEdit>(chat, "Önerilen Sorular");
                topics.SelectedIndex = 0;
                Assert.Equal("abcç", editor.Text);
                Click(chat, "Soruyu Ekle");
                Assert.NotEqual("abcç", editor.Text);
                Assert.True(editor.ContainsFocus);
                var question = ShowcaseQuestions[i];
                editor.Text = i == 2 ? question.Insert(question.IndexOf(' '), "\r\n") : question;
                Click(chat, "Gönder");
                await EventuallyAsync(() => Button(chat, "Yanıtı Kopyala").Enabled, "role answer " + (i + 1));
                Assert.Contains("Asistan", Field<RichTextBox>(chat, "Asistan Konuşması").Text);
                Assert.Equal(i != 1, Button(chat, "PDF Olarak Kaydet").Enabled);
                Assert.True(string.IsNullOrEmpty(editor.Text));
                Assert.Equal(i == 3, Button(chat, "Beden Rehberi").Enabled);
                await EvidenceAsync(gallery, $"chat-{i + 1}", window);
                // The physical screen caps a top-level window at its maximum track size.
                // Exercise the real dashboard layout container at full HD without scaling a bitmap.
                var layout = window.Controls.OfType<TableLayoutPanel>().Single();
                layout.Dock = DockStyle.None;
                layout.Size = new Size(1920, 1080);
                CrimsonTheme.Apply(true);
                await Task.Delay(150);
                Assert.Equal(new Size(1920, 1080), layout.Size);
                Assert.True(editor.Width > 1300, $"Composer did not expand at Full HD: {editor.Width}");
                if (gallery is not null)
                {
                    using var full = new Bitmap(layout.Width, layout.Height);
                    layout.DrawToBitmap(full, new Rectangle(Point.Empty, full.Size));
                    full.Save(Path.Combine(gallery, $"chat-{i + 1}-dark.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                Console.WriteLine($"PASS role {i + 1}, layout {layout.Width}x{layout.Height}, {window.DeviceDpi} DPI");
                layout.Dock = DockStyle.Fill;
                CrimsonTheme.Apply(false);
                Click(chat, "Yeni Sohbet");
                Assert.Empty(Field<RichTextBox>(chat, "Asistan Konuşması").Text);
                Assert.False(Button(chat, "PDF Olarak Kaydet").Enabled);
                window.Close();
                await actor.SignOutAsync();
            }
        }, TimeSpan.FromMinutes(6));
    }

    private sealed class ShowcaseLiveFactAttribute : InteractiveWinFormsFactAttribute
    {
        public ShowcaseLiveFactAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SFI_SHOWCASE_DATABASE")) ||
                Environment.GetEnvironmentVariable("SFI_ACADEMIC_GEMINI_FREE_APPROVED") != "1" ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("Gemini__ApiKey")))
                Skip = "Requires the separate academic store and an approved free project.";
        }
    }

    [ShowcaseLiveFact, Trait("Area", "AcademicLive")]
    public async Task UniversityGeminiKeyboardRoundTrip()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        await using var api = await TestApi.StartAsync("Development", runtime, settings: ["--AcademicLocalOnly=true"]);
        using var http = api.CreateClient();
        http.Timeout = TimeSpan.FromSeconds(30);
        var actor = new StaffApiClient(http);
        var owner = await actor.SignInAsync(true, new(DemoUsers[0], Credential(0)));
        var gallery = Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE");
        await RunOnDesktopAsync(async () =>
        {
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
            using var chat = new RetailAssistantForm(actor, owner, null);
            chat.Show();
            await EventuallyAsync(() => Button(chat, "Gönder").Enabled, "live options");
            var box = Field<MemoEdit>(chat, "Asistan Sorusu");
            Assert.True(Field<CheckEdit>(chat, "Gemini ile önerileri sırala").Checked);
            chat.Activate();
            box.Focus();
            await Task.Delay(300);
            Assert.True(chat.ContainsFocus && box.ContainsFocus);
            SendKeys.SendWait("abc");
            await EventuallyAsync(() => box.Text == "abc", "ordinary keys");
            SendKeys.SendWait("+{ENTER}");
            await EventuallyAsync(() => box.Text.Contains('\n'), "Shift+Enter");
            Assert.False(Button(chat, "Yanıtı Kopyala").Enabled);
            box.Text = "Bu ay hangi parçalar en çok tercih edilenler arasında?";
            Assert.True(box.ContainsFocus);
            SendKeys.SendWait("{ENTER}");
            await EventuallyAsync(() => !Button(chat, "Gönder").Enabled || Button(chat, "Yanıtı Kopyala").Enabled, "Enter submitted");
            for (var n = 0; n < 300 && !Button(chat, "Gönder").Enabled; n++) await Task.Delay(100);
            await EvidenceAsync(gallery, "live-routing", chat);
            Assert.Contains(Elements(chat), x => x.Visible && x.Text == "Gemini AI");
            Assert.Contains(Elements(chat), x => x.Visible && x.Text.StartsWith("En çok satanlar"));
            Assert.True(Button(chat, "PDF Olarak Kaydet").Enabled);
            Assert.Equal(1, Field<RichTextBox>(chat, "Asistan Konuşması").Text.Split("Siz\n").Length - 1);
            chat.Close();
        }, TimeSpan.FromSeconds(90));
        await actor.SignOutAsync();
        await api.StopAsync();
    }

    private sealed class InstalledDemoFactAttribute : InteractiveWinFormsFactAttribute
    {
        public InstalledDemoFactAttribute()
        {
            if (!Version.TryParse(Environment.GetEnvironmentVariable("SFI_SHOWCASE_VERSION"), out _))
                Skip = "Requires an explicitly selected, locally installed university package.";
        }
    }

    [InstalledDemoFact, Trait("Area", "Refinement")]
    public Task PackagedShowcaseAuthenticatesEachDemoRole() => RunOnDesktopAsync(async () =>
    {
        var version = Version.Parse(Environment.GetEnvironmentVariable("SFI_SHOWCASE_VERSION")!);
        var package = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartFashionInventory", "refinement", version.ToString(), "Desktop");
        using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
        using var session = new ShowcaseSession(package);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await session.StartAsync(timeout.Token);
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { BaseAddress = new Uri("https://localhost:7247") };
        var client = new StaffApiClient(http);
        Assert.Equal("Atölye Moda · Demo", (await client.StoreBrandAsync(timeout.Token)).Name);
        using var welcome = new ServerConnectionForm(new DesktopApiClient(http), client);
        welcome.UseShowcase(session);
        welcome.Show();
        await EventuallyAsync(() => Button(welcome, "Yönetim Girişi").Visible, "demo role choice");
        var choice = Field<ComboBoxEdit>(welcome, "Demo görevi");
        Assert.Equal(7, choice.Properties.Items.Count);
        await EvidenceAsync(Environment.GetEnvironmentVariable("SFI_SHOWCASE_EVIDENCE"), "demo", welcome);
        for (var i = 0; i < 7; i++)
        {
            choice.SelectedIndex = i;
            Assert.Equal(i == 0, Button(welcome, "Yönetim Girişi").Visible);
            Assert.Equal(i != 0, Button(welcome, "Personel Girişi").Visible);
            Assert.False(Button(welcome, "İlk Kurulum").Visible);
            var profile = await client.SignInAsync(i == 0, session.Login(i));
            Assert.Equal(i + 1, profile.Role.Id);
            var options = await client.GetAsync<ReportOptions>("/reports/options");
            if (i == 0) Assert.Equal(3, options.Departments.Length);
            await client.SignOutAsync();
        }
        welcome.Close();
    }, TimeSpan.FromMinutes(2));

    [ShowcaseFact, Trait("Area", "Refinement")]
    public async Task UniversityRecordsRemainScopedAndReconcile()
    {
        await using var db = ShowcaseDatabase(out var runtime);
        await ReconcileAsync(db);
        Assert.True(await db.Set<Notice>().AnyAsync());
        await using var api = await TestApi.StartAsync("Development", runtime, settings: ["--Gemini:ApiKey="]);
        using var http = api.CreateClient();
        var client = new StaffApiClient(http);
        for (var i = 0; i < DemoUsers.Length; i++)
        {
            await client.SignInAsync(i == 0, new(DemoUsers[i], Credential(i)));
            if (i == 0)
            {
                for (int k = 0; k < ApprovalLabels.Kinds.Length; k++)
                {
                    var history = await client.GetAsync<PageResult<ApprovalRow>>("/staff/approvals?kind=" + k);
                    if (k != 4) Assert.NotEmpty(history.Items);
                    Assert.All(history.Items, x => Assert.Equal(ApprovalLabels.Kinds[k], x.Kind));
                }
                var rejected = await client.GetAsync<PageResult<ApprovalRow>>("/staff/approvals?state=2");
                Assert.True(rejected.Total >= 3);
                Assert.All(rejected.Items, x => { Assert.NotNull(x.Decided); Assert.NotNull(x.Reviewer); Assert.NotNull(x.Reason); });
                var search = await client.GetAsync<PageResult<ApprovalRow>>("/staff/approvals?search=Efe&state=2&from=2020-01-01&kind=0");
                Assert.Single(search.Items);
                var page = await client.GetAsync<PageResult<ApprovalRow>>("/staff/approvals?kind=1&state=1&page=4");
                Assert.Equal(100, page.Total);
                Assert.Equal(25, page.Items.Length);
                var previous = await client.RetailReportAsync(new("Geçen ay en çok satılanlar", null, null, null, null), false, default);
                Assert.Equal("best", previous.Topic);
                Assert.True(previous.To < DateOnly.FromDateTime(DateTime.Today));
                var result = await client.RetailReportAsync(new("Neler oluyor?", null, null, null, null), false, default);
                Assert.Equal("unknown", result.Topic);
                var pdf = await client.RetailReportAsync(new(ShowcaseQuestions[0], null, null, null, null), true, default);
                using var stream = new MemoryStream();
                await RunOnDesktopAsync(() =>
                {
                    ReportForm.ExportPdf(pdf.Table!, pdf.Title, stream);
                    return Task.CompletedTask;
                });
                Assert.True(stream.ToArray().AsSpan().StartsWith("%PDF"u8));
            }
            else
            {
                var denied = await Assert.ThrowsAsync<StaffApiException>(() => client.GetAsync<PageResult<ApprovalRow>>("/staff/approvals"));
                Assert.Equal(HttpStatusCode.Forbidden, denied.Status);
                await DeniedAsync(client, "profit");
            }
            await client.SignOutAsync();
        }
        await api.StopAsync();
        await api.RestartAsync();
        await client.SignInAsync(true, new(DemoUsers[0], Credential(0)));
        Assert.Equal(100, (await client.GetAsync<PageResult<ApprovalRow>>("/staff/approvals?kind=1&state=1")).Total);
        Assert.Equal(StoreSetupState.Ready, (await client.StoreStatusAsync(default)).State);
        await ReconcileAsync(db);
    }
}
