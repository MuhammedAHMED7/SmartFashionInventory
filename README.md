# SmartFashionInventory Pro · MVP V4

![SmartFashionInventory](docs/diagrams/phase12/smartfashion-logo.svg)

**Akıllı Moda Mağazası ve Stok Yönetim Sistemi** · Nesne Tabanlı Programlama dönem projesi

DevExpress WinForms istemcisi, HTTPS üzerinden merkezi ASP.NET Core Web API'ye bağlanır. API, PostgreSQL'de envanter, kullanıcı ve belge kayıtlarını tutar. Ders sürümünde stok hareketinin izlenebilirliği, kasa onayı, iş rolü ve konum bazlı erişim birlikte doğrulanır.

| Görev | Başlıca işlemler |
|---|---|
| Mağaza Yöneticisi | Çalışan, yetki ve işlem onayı |
| Yönetici Yardımcısı | İnceleme, öneri, devredilen haklar |
| Reyon Sorumlusu | Konum stoğu, tedarik talebi ve teslim |
| Satıcı | Ürün, beden rehberi ve kasaya sepet |
| Kasiyer | Satış kuyruğu, fiş ve iade talebi |
| Depo Sorumlusu | Rezervasyon, sevk ve mal kabulü |
| Satın Alma Görevlisi | Tedarikçi ve satın alma siparişi |

Personel **Kaydol** üzerinden başvurur. Ayrı **Yönetim Girişi** ana yönetici içindir. İşlevler konum bazlı katalog ve stok, kısmi sevk/teslim, satın alma, kasa, iade, PostgreSQL'de saklanan ve SignalR ile bildirilen olaylar, denetim, rapor ve dışa aktarmadır. Crimson Noir açık/koyu görünüm ve merkezi mağaza ayarlarını destekler.

![Crimson Noir Cream ürün kartları](docs/screenshots/phase15/light/products-cards.png)

![Premium koyu tema ve yönetici panosu](docs/screenshots/phase15/dark/manager-dark-collapsed.png)

## Mimari ve teknoloji

C# · .NET 10 · Visual Studio 2026 · WinForms · DevExpress 26.1.7 · ASP.NET Core Web API · EF Core · Npgsql · PostgreSQL 16 · SignalR · Gemini · xUnit.

![Beş proje ve bileşenler](docs/diagrams/phase12/uml-bilesen.svg)

| Proje | Sorumluluk |
|---|---|
| `SmartFashionInventory` | DevExpress WinForms, çalışma alanları, tema ve HTTP istemcisi |
| `SmartFashionInventory.Api` | HTTPS, kimlik, RBAC, iş uçları, PostgreSQL ve bildirim |
| `SmartFashionInventory.Core` | Domain varlıkları ve uygulama kuralları |
| `SmartFashionInventory.Contracts` | Paylaşılan DTO ve durum sözleşmeleri |
| `SmartFashionInventory.Tests` | Birim, PostgreSQL, HTTPS, Windows UI ve seçici kabul |

## Masaüstünde günlük kullanım

Yerel mağaza bilgisayarında Docker Desktop'ı açın ve mevcut `sfi-v3-dev` konteynerinin çalıştığını doğrulayın. API kapalıysa **SmartFashionInventory Sunucu** kısayolunu, ardından **SmartFashionInventory Pro** kısayolunu açın. Visual Studio gerekmez. Bağlantı kesilirse istemci otomatik yeniden dener. Kurulumu tamamlanan mağazada **Personel Girişi** veya **Yönetim Girişi** kullanılabilir. Yeni mağazada ilk yönetici kurulumunu sahibi tamamlar. [Türkçe kurulum kılavuzu](docs/SETUP_GUIDE_TR.md)

## Geliştirme ve akademik doğrulama

1. Windows ve Visual Studio 2026'da .NET masaüstü ve ASP.NET iş yüklerini kurun. .NET 10 SDK/Desktop Runtime, DevExpress 26.1.7 kurulum ve yetkili NuGet kaynağı gerekir. Sentetik demo için PowerShell 7, Docker Desktop ve `postgres:16` imajı kullanılır. [DevExpress lisans kurulumu](https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key)
2. `dotnet restore SmartFashionInventory.slnx`, `dotnet dev-certs https --trust` ve `dotnet build SmartFashionInventory.slnx --no-restore` çalıştırın. Geliştirmede ayrı bir PostgreSQL sağlayın, şema rolüyle migration ve seed çalıştırın, API çalışma rolünü *Manage User Secrets* içinde `ConnectionStrings:InventoryV3` ile bağlayın. [PostgreSQL adımları](docs/POSTGRESQL_SETUP.md)
3. Visual Studio'da `SmartFashionInventory.slnx` ve **Phase 03 - HTTPS and WinForms** profiliyle F5 kullanın. `https://localhost:7147/health/live` ve `/health/ready` kontrolünde hazır olduğunda **Sunucu Bağlantısı** üzerinden giriş ekranını açın. Kurulum ve yerel güven yönetimi [çalıştırma kılavuzunda](docs/SETUP_GUIDE_TR.md).
4. Akademik demo için `./tools/Prepare-AcademicDemo.ps1` ve `./tools/Start-AcademicDemo.ps1` kullanın. Ayrı PostgreSQL fixture, test ve hazırlığı üretir. API adresi varsayılan `https://localhost:7247`. Test kanıtı `dotnet test ... --filter 'Phase=12'` ile fixture hazırlama sırasında elde edilir. Diğer seçici kapsamlar [test matrisinde](docs/TESTING.md) açıklanır.
5. **Yapay Zekâ Asistanı** her role yetkili konumlarındaki PostgreSQL raporlarını gösterir. Satıcı aynı ekrandan **Beden Rehberi** açabilir. Gemini anahtarı yalnız sunucuda tutulur. Akademik kullanım için faturalandırması kapalı ücretsiz bir Google AI Studio projesi kullanılır. [Gemini kurulumu](docs/GEMINI_SETUP_TR_AR.md)
6. `pg_dump -Fc` yedeğini korumalı dizinde saklayın. `pg_restore --exit-on-error` ile ayrı bir hedefe geri yükleyin, veri ve şema kontrolü yapın. [Geri yükleme kanıtı](docs/PHASE_11_REPORT.md) · [PostgreSQL pg_restore](https://www.postgresql.org/docs/16/app-pgrestore.html)

## Durum

**SmartFashionInventory Pro 4.17.1** — Phase 00–17'nin yerel sonuçları öğrenci tarafından onaylandı. Phase 17'nin 43 başarılı vakası korunur. Akademik son hazırlıkta iki hedefli API testi ve masaüstü bağlantı ekranı doğrulandı. Uygun ücretsiz Google projesiyle Gemini 3.5 Flash-Lite bağlantısı tamamlandı. Gerçek sağlayıcı, yetkilendirilmiş HTTPS/PostgreSQL beden rehberi, DevExpress Beden Rehberi ve perakende öneri seçimi için 4 hedefli canlı test PASS. 4.17.2 sunucu ve 4.17.1 istemci masaüstü kısayolları Visual Studio kapalıyken sıfırdan açılışla doğrulandı. HTTPS, PostgreSQL hazır durumu ve iki giriş penceresi PASS. [Gerçek Gemini ekranı](docs/screenshots/academic/real-gemini-size-guide.png). DX1000 değerlendirme uyarısı ve fiziksel ikinci cihaz doğrulaması açıktır. [Akademik son hazırlık](docs/ACADEMIC_FINALIZATION_REPORT.md) · [Phase 17](docs/PHASE_17_REPORT.md)

Phase 11 yerel doğrulaması öğrenci tarafından onaylandı: **30 PASS / 0 FAIL / 0 SKIP**. Phase 12 ayrı V3-T28 kabulü **1 PASS / 0 FAIL / 0 SKIP**: HTTPS, yedi gerçek rol paneli ve geri yükleme. Akademik kaynak teslimi, daha sonra öğretim elemanının örneğine göre hazırlanacak dönem raporu ve sunum ile tamamlanacaktır. Fiziksel ikinci cihaz, fiziksel aksesuarlar ve Windows Service doğrulaması açıklanan kapsamda bekliyor. DevExpress DX1000 değerlendirme uyarısı ile dağıtım izni ayrı takip edilir. [Phase 12 raporu](docs/PHASE_12_REPORT.md) · [Ticari hazırlık](docs/COMMERCIAL_READINESS.md)

## Belge dizini

- [MVP V4](docs/MVP_V4.md) · [Ticari aşamalar](docs/COMMERCIAL_PHASES.md) · [Phase 14 raporu](docs/PHASE_14_REPORT.md) · [Masaüstü dağıtımı](docs/DESKTOP_DEPLOYMENT.md) · [Phase 15 raporu](docs/PHASE_15_REPORT.md) · [Cream ve Noir ekranları](docs/screenshots/phase15/README.md) · [Phase 16 raporu](docs/PHASE_16_REPORT.md)
- [MVP V3](docs/MVP_V3_DRAFT.md) · [Aşamalar](docs/PHASES.md) · [İlerleme](docs/PROGRESS.md) · [Akademik teslim](docs/DELIVERY.md)
- [Kullanım kılavuzu](docs/USER_GUIDE_TR.md) · [Kurulum](docs/SETUP_GUIDE_TR.md) · [Ders uygunluğu](docs/ACADEMIC_REQUIREMENTS_TR.md) · [Canlı gösterim](docs/DEMO_SCRIPT_TR.md) · [Savunma soruları](docs/DEFENSE_QA_TR.md)
- [Mimari](docs/ARCHITECTURE.md) · [API](docs/API_DESIGN.md) · [Güvenlik](docs/SECURITY.md) · [ER ve UML](docs/diagrams/phase12/README.md)
- [Tasarım sistemi](docs/DESIGN_SYSTEM.md) · [UI/UX Pro Max](docs/SKILL_SETUP.md) · [Phase 09 ekranları](docs/screenshots/phase09/README.md) · [Gemini ekranları](docs/screenshots/phase10/README.md) · [Phase 11 ekranları](docs/screenshots/phase11/README.md)

Sırları, çalışma verisini, lisansları ve yerel ders föyünü Git dışında saklayın.
