# SmartFashionInventory

SmartFashionInventory, erkek, bayan ve çocuk kategorilerinde ürün ve stok takibi yapan C#/.NET DevExpress WinForms uygulamasıdır.

Uygulama; satıcı girişi, ürün ve stok ekleme, satış/stok düşme, filtreleme, kritik stok takibi, stok hareket geçmişi, Excel/CSV/PDF dışa aktarma ve boy-kilo bazlı Gemini yapay zekâ rehberi özelliklerini içerir. Formlar geniş PC ekranlarından dar pencere ölçülerine kadar uyum sağlayacak şekilde DevExpress kontrolleri ve responsive `TableLayoutPanel`/`FlowLayoutPanel` düzenleriyle tasarlanmıştır.

## Kullanılan teknolojiler

- C# ve .NET 10 WinForms
- DevExpress WinForms ve WXI tema
- Entity Framework Core
- Npgsql Entity Framework Core PostgreSQL provider
- Neon PostgreSQL
- Google Gemini REST API (`gemini-2.5-flash`)
- Generic repository ve katmanlı OOP mimarisi

## Proje yapısı

- `Entities/`: Category, Product, Seller ve StockMovement entity sınıfları
- `Data/`: PostgreSQL bağlantısı, EF Core DbContext ve seed işlemleri
- `Repositories/`: Generic CRUD repository
- `Services/`: Envanter ve Gemini rehberi servisleri
- `Migrations/`: EF Core migration dosyaları
- `LoginForm`, `MainForm`, `GuideForm`, `MovementHistoryForm`: DevExpress kullanıcı arayüzleri

## Proje belgeleri

- [MVP V2](MVP.md)
- [Phase 00 — Denetim](docs/AUDIT.md)
- [Phase 01 — Kurulum ve güvenlik](docs/PHASE_01_REPORT.md)
- [Aşama takibi](docs/PROGRESS.md)

## Kurulum ve güvenli ayarlar

1. Windows üzerinde .NET 10 SDK, Visual Studio 2026 ve DevExpress WinForms 26.1.7 kullanın. NuGet, lisanslı DevExpress paket kaynağını veya Unified Installer ile gelen yerel paketleri görebilmelidir. Lisansı DevExpress üzerinden etkinleştirin. [DevExpress lisans kurulumu](https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key)
2. Çözüm dizininde `dotnet restore SmartFashionInventory.slnx` ve `dotnet build SmartFashionInventory.slnx --no-restore` çalıştırın.
3. `SmartFashionInventory/appsettings.example.json` dosyasını `%LOCALAPPDATA%\SmartFashionInventory\settings.local.json` konumuna kopyalayın. Ayarları yalnızca kendi makinenizde doldurun. Başka bir yerel dosya için `SMARTFASHIONINVENTORY_SETTINGS_FILE` değişkenine tam dosya yolunu verin. `SMARTFASHIONINVENTORY_DB_CONNECTION` tanımlıysa bağlantı için önceliklidir. Gemini ayarlarında `GEMINI_API_KEY` ve `GEMINI_MODEL` JSON değerlerini geçersiz kılar. Eksik Gemini anahtarı envanter ekranlarını engellemez.
4. Bu aşamada uygulama hâlâ PostgreSQL kullanır. Uzak bağlantılar için doğrulanan TLS gerekir (`SSL Mode=VerifyFull`). Mevcut Neon veritabanı yerine ayrı ve atılabilir bir yerel PostgreSQL veritabanı kullanın. Uygulamanın normal açılışı migration veya seed çalıştırmaz.

### Yalnızca yerel test veritabanına örnek veri

Önce boş, atılabilir ve size ait bir PostgreSQL test veritabanı hazırlayın. Ayarlarda sunucu olarak geri döngü IP adresini kullanın (örneğin `127.0.0.1`). Test için ayrı hesap bilgilerini `SMARTFASHIONINVENTORY_DEMO_USERNAME` ve `SMARTFASHIONINVENTORY_DEMO_PASSWORD` değişkenlerinde yerel olarak tanımlayın. Örnek veri hazırlamayı yalnızca bu hedefi doğruladıktan sonra açıkça çağırın.

```powershell
dotnet run --project SmartFashionInventory/SmartFashionInventory.csproj -- --seed-only
dotnet run --project SmartFashionInventory/SmartFashionInventory.csproj
```

Örnek veri işlemi önce mevcut PostgreSQL migration zincirini yerel test hedefine uygular, ardından boş satıcı ve ürün tablolarını doldurur. Parola özeti ve güvenli oturum Phase 03 kapsamındadır. Test parolasını başka bir hesapta kullanmayın. SQLite hedefi ve ayrı test dosyası yaklaşımı [geçiş planında](docs/SQLITE_MIGRATION.md) açıklanır.

## Temel kullanım

1. Yerel test satıcısı hesabıyla giriş yapın.
2. MainForm’da kategori, ürün/marka/beden araması ve kritik stok filtresini kullanın.
3. `Ürün / Stok Ekle` ile yeni ürün veya mevcut ürüne stok girişi yapın.
4. `Stok Düş / Satış` ile seçili ürünün stok çıkışını kaydedin.
5. `Hareket Geçmişi` ekranında giriş/çıkış kayıtlarını ürün, kategori veya açıklamaya göre filtreleyin.
6. `Dışa Aktar` ile ürün gridini Excel, CSV veya PDF olarak kaydedin.
7. `Yapay Zeka Rehberi` ekranında boy, kilo, kategori ve tercih notu girerek stoktaki ürünler için yaklaşık beden önerisi alın.

## Güvenlik notu

Yerel ayarları, API anahtarlarını, bağlantı dizelerini, lisans dosyalarını, parolaları ve veritabanı yedeklerini Git dışında saklayın. Uygulama yerel ayar dosyalarını derleme veya yayımlama çıktısına kopyalamaz.
