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

## Kurulum

1. .NET 10 SDK, Visual Studio ve DevExpress WinForms kurulumunu tamamlayın.
2. Proje klasöründe paketleri geri yükleyin:

   ```powershell
   dotnet restore
   ```

3. `SmartFashionInventory/appsettings.Development.json` dosyasını yerel olarak oluşturun. Bu dosya `.gitignore` içindedir ve repoya yüklenmemelidir:

   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Host=...;Database=...;Username=...;Password=...;SSL Mode=Require;Trust Server Certificate=true"
     },
     "Gemini": {
       "ApiKey": "GEMINI_API_KEY_BURAYA",
       "Model": "gemini-2.5-flash"
     }
   }
   ```

   Gemini anahtarı yerine Windows ortam değişkeni de kullanılabilir:

   ```powershell
   $env:GEMINI_API_KEY = "GEMINI_API_KEY_BURAYA"
   ```

4. Migration’ları Neon PostgreSQL’e uygulayın:

   ```powershell
   dotnet ef database update `
     --project .\SmartFashionInventory\SmartFashionInventory.csproj `
     --startup-project .\SmartFashionInventory\SmartFashionInventory.csproj
   ```

5. Derleyin ve çalıştırın:

   ```powershell
   dotnet build .\SmartFashionInventory.slnx
   dotnet run --project .\SmartFashionInventory\SmartFashionInventory.csproj
   ```

Uygulama ilk açılışta eksik kategorileri, test satıcısını ve örnek ürünleri seed eder.

## Test hesabı

Yerel seed ile oluşturulan test hesabı:

```text
Kullanıcı adı: satici
Şifre: 1234
```

## Temel kullanım

1. Satıcı hesabıyla giriş yapın.
2. MainForm’da kategori, ürün/marka/beden araması ve kritik stok filtresini kullanın.
3. `Ürün / Stok Ekle` ile yeni ürün veya mevcut ürüne stok girişi yapın.
4. `Stok Düş / Satış` ile seçili ürünün stok çıkışını kaydedin.
5. `Hareket Geçmişi` ekranında giriş/çıkış kayıtlarını ürün, kategori veya açıklamaya göre filtreleyin.
6. `Dışa Aktar` ile ürün gridini Excel, CSV veya PDF olarak kaydedin.
7. `Yapay Zeka Rehberi` ekranında boy, kilo, kategori ve tercih notu girerek stoktaki ürünler için yaklaşık beden önerisi alın.

## Güvenlik notu

Bağlantı dizeleri, Gemini API anahtarları ve diğer gizli bilgiler kaynak koda veya GitHub reposuna eklenmemelidir. `appsettings.Development.json`, `secrets.json` ve ortam değişkenleri yalnızca yerel geliştirme için kullanılmalıdır.
