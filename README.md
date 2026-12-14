# SmartFashionInventory

SmartFashionInventory, C# ve .NET 10 ile geliştirilen DevExpress WinForms mağaza yönetimi uygulamasıdır. MVP V3, ayrı Windows bilgisayarlarında çalışan personeli HTTPS üzerinden merkezi ASP.NET Core Web API'ye bağlar. Sunucu, Entity Framework Core ve Npgsql ile PostgreSQL kullanır.

**Durum**. Phase 00 ve Phase 01 onaylandı. Öğrenci Phase 02'yi yerel test kapsamıyla onayladı. İki bağımsız Windows cihazıyla ağ testi Phase 11'e ertelendi ve DevExpress dağıtım lisansı doğrulaması bekliyor. Öğrenci Phase 03'ü yerel kabul testleri kapsamında onayladı. Phase 04–09 yerel doğrulama kapsamında tamamlandı. Phase 10 beden rehberi yerel HTTP simülasyonuyla doğrulandı. Gerçek Gemini doğrulaması bekliyor. Phase 11 yerel regresyon, performans ve PostgreSQL geri yükleme sonuçları belgelenmiştir. WinForms, sunucu hazır olduğunda **Personel Girişi**, **Yönetim Girişi** ve personel kaydı sunar.

| Proje | Sorumluluk |
|---|---|
| `SmartFashionInventory` | Mevcut DevExpress WinForms istemcisi |
| `SmartFashionInventory.Api` | Merkezi API, sağlık uçları, EF Core ve Npgsql |
| `SmartFashionInventory.Core` | Domain varlıkları ve uygulama mantığı |
| `SmartFashionInventory.Contracts` | İstemci ve API arasındaki DTO'lar |
| `SmartFashionInventory.Tests` | Birim, HTTPS ve PostgreSQL entegrasyon testleri |

## Çalıştırma

1. Visual Studio 2026, .NET 10 SDK ve DevExpress WinForms 26.1.7 ile `SmartFashionInventory.slnx` dosyasını açın. Yetkili DevExpress paket kaynağını ve lisansı hazırlayın. [DevExpress lisans kurulumu](https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key)
2. Proje kökünde `dotnet restore SmartFashionInventory.slnx` ve `dotnet build SmartFashionInventory.slnx --no-restore` çalıştırın. Derlemeden önce açık eski uygulama oturumunu kapatın. Çıkarılmış DevExpress çevrimdışı paketleriyle Restore ayrıntıları [Phase 02 raporundadır](docs/PHASE_02_REPORT.md).
3. Ayrı bir PostgreSQL geliştirme veritabanı hazırlayın, V3 migration'larını uygulayın ve örnek envanteri ekleyin. API bağlantısını **Manage User Secrets** üzerinden yalnızca sunucu projesine tanımlayın. [PostgreSQL, Visual Studio ve LAN adımları](docs/POSTGRESQL_SETUP.md)
4. Çözümün başlangıç menüsünde **Phase 03 - HTTPS and WinForms** profilini seçip **F5**'e basın. `https://localhost:7147/health/live` ve `/health/ready` uçlarını kontrol edin. WinForms'ta **Bağlantıyı Kontrol Et** düğmesini kullanın. İstemciye başka bir sunucu vermek için `SFI_API_BASE_URL` veya yerel istemci ayarındaki `ApiBaseUrl` değerini kullanın.
5. İlk mağaza yöneticisini yetkili sunucu konsolunda bir kez oluşturun. Çalışanlar **Personel Girişi → Kaydol** ile başvurur. Mağaza yöneticisi **Yönetim Girişi → Çalışanlar** üzerinden son kararı verir. [Yönetici kurulumu ve kabul adımları](docs/PHASE_03_REPORT.md)

Phase 01 uygulamasının PostgreSQL erişim kodu ve migration geçmişi inceleme için korunur. WinForms derlemesine doğrudan bağlantı kodu veya Npgsql eklenmez. Phase 03 kimlik ve çalışan yönetimini kapsar. Phase 04, rol panolarındaki **Ürünler** ve **Stok Yönetimi** alanlarında ürün varyantlarını, görselleri, konum bazlı stokları ve yönetici onaylı stok düzeltmelerini sunar. Phase 05, **Stok Talepleri** alanında çok kalemli talepleri, rezervasyonu, sevkiyatı, kısmi teslimatı ve teslimat farklarını kapsar. Phase 06, **Satın Alma** alanında tedarikçileri, satın alma siparişlerini, yönetici onayını ve depoda mal kabulü kapsar. Phase 07, Satıcı ve Kasa panellerinde satış taleplerini, fişleri ve yönetici onaylı iadeleri sunar. Phase 08, **Bildirimler**, **Gösterge Paneli** ve **Raporlar** alanlarını PostgreSQL ve SignalR ile sunar. Rapor ve dışa aktarma kapsamı, kullanıcının rolüne ve iş konumuna bağlıdır. Phase 09, Crimson Noir görünümünü, yetkiye bağlı yan menüyü, açık ve koyu temaları ve kart görünümünü uygular. **Ayarlar** menüsünde yerel mağaza adı ve logo ayarlanabilir.

## Yapay Zekâ Beden Rehberi

Satıcı, **Satış → Yapay Zekâ Beden Rehberi** üzerinden kendi satış konumundaki ürünlere bakabilir. Gemini anahtarı geliştirmede yalnızca `SmartFashionInventory.Api` projesinin **Manage User Secrets** alanında `Gemini:ApiKey` olarak tutulur. Sunucu modelini `Gemini:Model` belirler. [Kurulum ve yerel doğrulama](docs/PHASE_10_REPORT.md) · [Ekran görüntüleri](docs/screenshots/phase10/README.md)

## Belgeler

- [MVP V3](docs/MVP_V3_DRAFT.md) · [Aşamalar](docs/PHASES.md) · [İlerleme](docs/PROGRESS.md)
- [Mimari](docs/ARCHITECTURE.md) · [API](docs/API_DESIGN.md) · [Güvenlik](docs/SECURITY.md)
- [Uygulanan veritabanı ve ER şeması](docs/DB_SCHEMA.md) · [Migration ve geri yükleme](docs/DB_CONVERSION_REPORT.md) · [Test matrisi](docs/TESTING.md)
- [Phase 00](docs/AUDIT.md) · [Phase 01](docs/PHASE_01_REPORT.md) · [Phase 02](docs/PHASE_02_REPORT.md) · [Phase 03](docs/PHASE_03_REPORT.md) · [Phase 04](docs/PHASE_04_REPORT.md) · [Phase 05](docs/PHASE_05_REPORT.md) · [Phase 06](docs/PHASE_06_REPORT.md) · [Phase 07](docs/PHASE_07_REPORT.md) · [Phase 08](docs/PHASE_08_REPORT.md) · [Phase 09](docs/PHASE_09_REPORT.md) · [Ekran görüntüleri](docs/screenshots/phase09/README.md) · [Crimson Noir](docs/DESIGN_SYSTEM.md) · [UI/UX Pro Max](docs/SKILL_SETUP.md)
- [Phase 11 doğrulama raporu](docs/PHASE_11_REPORT.md) · [Windows ekran görüntüleri](docs/screenshots/phase11/README.md) · [Ticari hazırlık planı](docs/COMMERCIAL_READINESS.md)
- [MVP V2](docs/archive/MVP_V2.md) · [SQLite plan arşivi](docs/SQLITE_MIGRATION.md) · [Dönem projesi teslimi](docs/DELIVERY.md)

Bağlantı dizelerini, anahtarları, parolaları, lisans dosyalarını, yerel ayarları, veritabanı kopyalarını ve ders föyünü Git dışında tutun.
