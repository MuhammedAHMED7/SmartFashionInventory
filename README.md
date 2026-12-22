# SmartFashionInventory Pro · MVP V4 · 4.17.13

![SmartFashionInventory](docs/diagrams/phase12/smartfashion-logo.svg)

**Akıllı Moda Mağazası ve Stok Yönetim Sistemi** · Nesne Tabanlı Programlama dönem projesi

DevExpress WinForms istemcisi, HTTPS üzerinden merkezi ASP.NET Core Web API'ye bağlanır. API, PostgreSQL'de envanter, kullanıcı ve belge kayıtlarını tutar. Ders sürümünde stok hareketinin izlenebilirliği, kasa onayı, iş rolü ve konum bazlı erişim birlikte doğrulanır.

| Görev | Başlıca işlemler |
|---|---|
| Mağaza Yöneticisi | Çalışan, yetki ve işlem onayı |
| Yönetici Yardımcısı | İnceleme, öneri, devredilen haklar |
| Reyon Sorumlusu | Konum stoğu, tedarik talebi ve teslim |
| Satış Danışmanı | Ürün, beden rehberi ve kasaya sepet |
| Kasiyer | Satış kuyruğu, fiş ve iade talebi |
| Depo Sorumlusu | Rezervasyon, sevk ve mal kabulü |
| Satın Alma Görevlisi | Tedarikçi ve satın alma siparişi |

Personel **Kaydol** üzerinden başvurur. Ayrı **Yönetim Girişi** ana yönetici içindir. İşlevler konum bazlı katalog ve stok, kısmi sevk/teslim, satın alma, kasa, iade, PostgreSQL'de saklanan ve SignalR ile bildirilen olaylar, denetim, rapor ve dışa aktarmadır. Crimson Noir açık/koyu görünüm ve merkezi mağaza ayarlarını destekler.

![Crimson Noir Cream ürün kartları](docs/screenshots/studio/products-day.png)

![Koyu tema ve yönetici panosu](docs/screenshots/studio/manager-night.png)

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

## Fashion mağazası · 4.17.13

[Akademik teslim içeriği](docs/DELIVERY.md) · [Menü tasarımları ve test sonuçları](docs/MENU_DESIGN_REPORT.md)

[Ana sayfa, model bazlı stok ve asistan](docs/STORE_EXPERIENCE_REPORT.md) · [Ortak vitrin](docs/screenshots/studio/shop-night.png) · [Yönetim](docs/screenshots/studio/manager-day.png)

Ana Sayfa'da **Mağaza** ortak vitrini açar. **Yönetim** yalnızca mağaza yöneticisinde görünür. Personel **Görevim** ile kendi paneline döner. **Stok Durumu** her model için tek satır, tek fotoğraf ve stokta bulunan / tanımlı çeşit sayılarını gösterir. **Beden ve konumları aç** düğmesi SKU ayrıntılarına götürür. Gemini açıkken serbest soru metni ve önceki sohbet sorusu Google'a gönderilebilir. Kişisel veya gizli bilgi girmeyin.

[Panel, ürünler ve ayarlar](docs/PREMIUM_DASHBOARD_REPORT.md) · [Personel kılavuzu](docs/STAFF_GUIDE_TR.md)

Satış danışmanı ana sayfada **Ctrl+K** ile ürün adı, SKU veya barkod arayabilir. Ana sayfadaki **Yapay Zekâ Asistanı** düğmesi sohbeti açar. **Kritik stok** ve **Çok satanlar** kartlarından doğrudan ürün ayrıntılarını açabilir. [Panel ve ekran görüntüleri](docs/PREMIUM_DASHBOARD_REPORT.md) Ürün satırına tıklayarak sağ paneli, çift tıklayarak ayrıntı penceresini açın. Görünüm ve bildirim tercihlerini **Ayarlar** üzerinden kaydedin. Kaynak paketi 4.17.13 olarak derlenir. Mevcut mağazada 4.17.13 istemcisi 4.17.12 API ile çalışır. [Ürün kartları ve kontroller](docs/PRODUCT_GALLERY_REPORT.md)

[Giriş ekranı ve test sonuçları](docs/FINAL_CORRECTIONS_REPORT.md#4178) · [Gündüz](docs/screenshots/entry/day.png) · [Gece](docs/screenshots/entry/maximized.png)

Erkek, Kadın ve Çocuk reyonlarında 18'er ürün türü bulunuyor. **Ürünler** ekranında önce reyonu seçin. Tek türü görmek için **Tüm alt kategoriler** listesinden örneğin **Bol Pantolon** seçip **Ara / Filtrele** düğmesini kullanın. Yeni örneklerin kodu **AKD2-** ile başlar.

**SmartFashionInventory Pro** kısayolundan mevcut yönetici hesabıyla giriş yapın. Fashion mağazasında **AKD-** kodlu akademik koleksiyon ve örnek işlemler artık gerçek kayıtlarla aynı raporlarda görünür. Demo ekleme aracını yeniden çalıştırmanız gerekmez. Ürün ve görsel yönetimi yöneticiye özeldir. Beden danışmanlığı için ölçüleri yazın, ardından örneğin **Gömlek** diye yanıtlayın.

[Son kabul düzeltmeleri, test sonuçları ve ekranlar](docs/FINAL_CORRECTIONS_REPORT.md)

## Üniversite gösterimi

Docker Desktop hazırken **SmartFashionInventory Akademik Demo** kısayolunu açın. **Atölye Moda · Demo** yazısını kontrol edin. Listeden bir görev seçin, görünen giriş düğmesine ve ardından **Giriş Yap** düğmesine basın. Demo, korumalı örnek hesapları kullanır. Gerçek parolanızı girmeyin. Rol değiştirmek için oturumu kapatın. Ayrı veritabanında 60 model, 180 SKU, 100 tamamlanmış satış, 10 kasa bekleyeni ve üç aylık hareket örnekleri bulunur.

[Gösterim akışı](docs/DEMO_SCRIPT_TR.md) · [Kurulum](docs/SETUP_GUIDE_TR.md) · [Son doğrulama ve görseller](docs/FINAL_REFINEMENT_REPORT.md)

## Geliştirme ve akademik doğrulama

1. Windows ve Visual Studio 2026'da .NET masaüstü ve ASP.NET iş yüklerini kurun. .NET 10 SDK/Desktop Runtime, DevExpress 26.1.7 kurulum ve yetkili NuGet kaynağı gerekir. Sentetik demo için PowerShell 7, Docker Desktop ve `postgres:16` imajı kullanılır. [DevExpress lisans kurulumu](https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key)
2. `dotnet restore SmartFashionInventory.slnx`, `dotnet dev-certs https --trust` ve `dotnet build SmartFashionInventory.slnx --no-restore` çalıştırın. Geliştirmede ayrı bir PostgreSQL sağlayın, şema rolüyle migration ve seed çalıştırın, API çalışma rolünü *Manage User Secrets* içinde `ConnectionStrings:InventoryV3` ile bağlayın. [PostgreSQL adımları](docs/POSTGRESQL_SETUP.md)
3. Geliştirici olarak `SmartFashionInventory.slnx` ve **Phase 03 - HTTPS and WinForms** profiliyle F5 kullanabilirsiniz. **Hoş Geldiniz** ekranı hazır durumunu kendisi denetler.
4. Yeni, izole sunum ortamını bir kez oluşturmak için [PowerShell 7 ve paket adımlarını](docs/SETUP_GUIDE_TR.md#akademik-gösterim) izleyin. Hazırlama sırasında `-Showcase` seçeneğini kullanın.
5. **Yapay Zekâ Asistanı** her role yetkili konumlarındaki PostgreSQL raporlarını gösterir. Satış Danışmanı aynı ekrandan **Beden Rehberi** açabilir. Gemini anahtarı yalnız sunucuda tutulur. Akademik kullanım için faturalandırması kapalı ücretsiz bir Google AI Studio projesi kullanılır. [Gemini kurulumu](docs/GEMINI_SETUP_TR_AR.md)
6. `pg_dump -Fc` yedeğini korumalı dizinde saklayın. `pg_restore --exit-on-error` ile ayrı bir hedefe geri yükleyin, veri ve şema kontrolü yapın. [Geri yükleme kanıtı](docs/PHASE_11_REPORT.md) · [PostgreSQL pg_restore](https://www.postgresql.org/docs/16/app-pgrestore.html)

## Durum

**4.17.13 · Onaylı akademik kaynak sürümü** — İki görünümde menüler, ürün kartları ve sepet güncellendi. Son yerel arayüz doğrulamasında 15 farklı hedefli test geçti.

**Önceki 4.17.11 doğrulaması** — Phase 00–17 yerel sonuçları onaylıdır. Yeni karşılama ekranı, yedi görev için sohbet, kategori kartları ve yöneticinin Onay Merkezi yerel Windows ortamında doğrulandı. Gerçek Gemini yönlendirmesi bir soruyla sınandı. Ücretsiz kota ve ağ bağlantısı gerekir. DevExpress DX1000 ve bağımsız ikinci cihaz sınırlamaları sürüyor. [Son kontroller](docs/FINAL_REFINEMENT_REPORT.md) · [Önceki hazırlık](docs/ACADEMIC_FINALIZATION_REPORT.md) · [Phase 17](docs/PHASE_17_REPORT.md)

Phase 11 yerel doğrulaması öğrenci tarafından onaylandı: **30 PASS / 0 FAIL / 0 SKIP**. Phase 12 ayrı V3-T28 kabulü **1 PASS / 0 FAIL / 0 SKIP**: HTTPS, yedi gerçek rol paneli ve geri yükleme. Akademik kaynak teslimi, daha sonra öğretim elemanının örneğine göre hazırlanacak dönem raporu ve sunum ile tamamlanacaktır. Fiziksel ikinci cihaz, fiziksel aksesuarlar ve Windows Service doğrulaması açıklanan kapsamda bekliyor. DevExpress DX1000 değerlendirme uyarısı ile dağıtım izni ayrı takip edilir. [Phase 12 raporu](docs/PHASE_12_REPORT.md) · [Ticari hazırlık](docs/COMMERCIAL_READINESS.md)

## Belge dizini

- [MVP V4](docs/MVP_V4.md) · [Ticari aşamalar](docs/COMMERCIAL_PHASES.md) · [Phase 14 raporu](docs/PHASE_14_REPORT.md) · [Masaüstü dağıtımı](docs/DESKTOP_DEPLOYMENT.md) · [Phase 15 raporu](docs/PHASE_15_REPORT.md) · [Cream ve Noir ekranları](docs/screenshots/phase15/README.md) · [Phase 16 raporu](docs/PHASE_16_REPORT.md)
- [MVP V3](docs/MVP_V3_DRAFT.md) · [Aşamalar](docs/PHASES.md) · [İlerleme](docs/PROGRESS.md) · [Akademik teslim](docs/DELIVERY.md)
- [Kullanım kılavuzu](docs/USER_GUIDE_TR.md) · [Kurulum](docs/SETUP_GUIDE_TR.md) · [Ders uygunluğu](docs/ACADEMIC_REQUIREMENTS_TR.md) · [Canlı gösterim](docs/DEMO_SCRIPT_TR.md) · [Savunma soruları](docs/DEFENSE_QA_TR.md)
- [Mimari](docs/ARCHITECTURE.md) · [API](docs/API_DESIGN.md) · [Güvenlik](docs/SECURITY.md) · [ER ve UML](docs/diagrams/phase12/README.md)
- [Tasarım sistemi](docs/DESIGN_SYSTEM.md) · [UI/UX Pro Max](docs/SKILL_SETUP.md) · [Phase 09 ekranları](docs/screenshots/phase09/README.md) · [Gemini ekranları](docs/screenshots/phase10/README.md) · [Phase 11 ekranları](docs/screenshots/phase11/README.md)

Sırları, çalışma verisini, lisansları ve yerel ders föyünü Git dışında saklayın.
