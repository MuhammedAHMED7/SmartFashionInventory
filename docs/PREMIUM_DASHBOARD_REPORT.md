# SmartFashionInventory Pro · Panel, ürünler ve ayarlar

## 21 Aralık 2026 · Satış danışmanı ana sayfası · 4.17.10

Ana sayfa, danışmanın yetkili reyonlarını ve günlük işlerini öne çıkarır. Beş gösterge, son yedi günün satış adedi, kritik ürünlerin beden ve renkleri, son 30 günün en çok satan dört ürünü ve son iki işlem aynı ekrandadır. Kasaya gönderilen talepler satış onaylanana kadar ciroya eklenmez. Stok önerisi yerel kuralla üretilir ve yeni bir Gemini çağrısı yapmaz.

![Açık görünüm, 1366×768](screenshots/home/seller-day.png)
![Koyu görünüm, 1366×768](screenshots/home/seller-night.png)
[1920×1080 pencere, dar menü](screenshots/home/dark-home.png) · [Önceki yerleşim](screenshots/premium/after-home.png)

Görüntüler yalıtılmış PostgreSQL test mağazasında gerçek WinForms kontrollerinden alındı. Hesap ve satışlar örnektir. 1920×1080 bir test penceresi boyutudur.

| Seçici doğrulama | Sonuç |
| --- | --- |
| Release 4.17.10 | PASS · 0 hata, 1 DX1000 lisans uyarısı |
| StaffWinFormsTests.PremiumWorkspace | PASS · yedi rol, konum ve maliyet kapsamı, ürün ve stok, sepet, filtreler, görünüm tercihleri ve yeniden açılış |
| StaffWinFormsTests.SalesHomeNavigation | PASS · Ctrl+K, SKU araması, iki karttan doğru ürün ayrıntıları, kritik stok listesi, kasa kuyruğu, tema ve bağlantı etiketi |
| Yerel kurulum | PASS · Pro, Sunucu ve Akademik Demo kısayol hedefleri 4.17.10. HTTPS live ve ready healthy, mağaza ready |
| Yeni kısayoldan gerçek hesapla giriş, bağımsız ikinci cihaz, tüm DPI oranları ve tam regresyon | NOT RUN · Açık oturumlar korundu. Seçici testlerde deneme hesapları kullanıldı. |

İlk koşuda DevExpress alan grafiğinde işaretçi ayarına erişim hatası düzeltildi. İşaretçiler ayrı çizgide gösteriliyor. Küçük penceredeki başlık ve tarih sıkışıklığı giderildi. Son iki test birlikte 2 PASS / 0 FAIL / 0 SKIP (33,74 sn). Mevcut hesaplar ve mağaza şeması değişmedi. Eski sürüme dönüş için istemci ve sunucu birlikte 4.17.9 sürümüne alınabilir.

## Önceki sürüm · 4.17.9

21 Aralık 2026 · İstemci ve API 4.17.9 · Akademik arayüz düzeltmesi

## Sonuç

Gerçek Windows uygulamasında yedi rolün paneli açıldı. Satış danışmanının ana sayfasında personel ve reyon bilgisi, üç hızlı işlem, beş gösterge, satış eğrisi, stok dağılımı, fotoğraflı çok satanlar, bildirimler ve asistan önerisi var. Paylaşılan bağlantıda dördüncü tasarım görünmediğinden yerleşim için yazılı Option 4 tarifi ve görünen Crimson Noir Cream örnekleri kullanıldı.

![Önceki ana sayfa](screenshots/premium/before-home.png)

![Yeni ana sayfa](screenshots/premium/after-home.png)

[1920×1080 koyu görünüm](screenshots/premium/dark-home.png) · [Yönetici](screenshots/premium/role-0.png) · [Yardımcı](screenshots/premium/role-1.png) · [Reyon](screenshots/premium/role-2.png) · [Kasa](screenshots/premium/role-4.png) · [Depo](screenshots/premium/role-5.png) · [Satın alma](screenshots/premium/role-6.png)

## Verinin kapsamı

- API, oturumu ve konum yetkilerini sunucuda çözümler. Satış danışmanı kendi tamamlanmış satışlarını, kasiyer kendi onayladığı satışları, yönetici mağaza genelini görür. Satış yetkisi olmayan rollere yeni satış özeti verilmez. Diğer rapor seçenekleri mevcut rol denetimlerini kullanır.
- Günlük satış adedi fiş satırlarındaki miktarların toplamıdır. Tutar iadeler düşülmeden hesaplanan brüt satış tutarıdır. Yedi gün bugünü içerir ve İstanbul takvimini kullanır. Satışsız günler sıfırdır. Çok satan üç SKU son 30 günün tamamlanmış satış adetlerine göre sıralanır. Gösterilen fiyat güncel satış fiyatıdır.
- Kullanılabilir stok fiziksel stoktan rezervasyonlar düşülerek hesaplanır. Kritik gösterge eşik veya altındaki farklı SKU sayısıdır. Birden fazla konumdaki ürün satırında herhangi bir yetkili konum kritikse durum kritiktir. Bekleyen talepler aktif kasa kuyruğundan gelir. Satış hedefi eklenmedi.
- Asistanın mevcut yerel raporlama motoru yetkili ürün, stok veya işlem verisini kullanır. Ana sayfa Gemini çağrısı yapmaz. Bildirimler mevcut alıcı kapsamına göre gelir. Sayfaya dönünce veya Yenile ile göstergeler tekrar yüklenir.

## Ürünler ve stok

[Önceki tablo](screenshots/premium/before-products.png) · [Yeni tablo](screenshots/premium/after-products.png) · [Koyu tablo](screenshots/premium/dark-products.png) · [Stok durumu](screenshots/premium/stock.png)

![Tek tıklama ve önizleme](screenshots/premium/preview.png)

[Çift tıklama ve detaylar](screenshots/premium/details.png) · [Sepete eklenen ürün](screenshots/premium/cart.png)

Fotoğraf ve satış fiyatı solda sabittir. SKU, beden, renk, konum, kullanılabilir miktar ve durum görünür. Ürün listesi için konum bakiyeleri sayfa başına tek gruplu sorguyla okunur. Görünen satırların fotoğrafları sınırlı eşzamanlılıkla yüklenir. Kırmızı seçim, sağ önizleme ve ayrı detay penceresi aynı ürün modelini kullanır. Eksik barkod çizgi ile belirtilir. **Sepete Ekle** mevcut satış akışını açar. Sunucu satış konumunu, fiyatı ve stok durumunu yeniden denetler. Satış danışmanına gönderilen ürün ve stok kayıtlarında maliyet, alış fiyatı veya kâr alanı bulunmaz.

## Ayarlar sorununun teşhisi

Eski sürümde kontrolü UI iş parçacığında çalıştırınca 472×284 boyutunda Görünüm penceresi açıldı. Sahibi ana paneldi, modal durum doğruydu. Etkin sayfa **Ana Sayfa** olarak kaldı. Tamamen tepkisiz kalma yeniden üretilemedi. Doğrulanabilen sorun Ayarlar düğmesinin sayfa listesine eklenmeden doğrudan AppearanceForm açmasıydı. Sahiplik veya iş parçacığı hatası saptanmadı.

Ayarlar artık diğer sayfalar gibi gezinme geçmişine kaydolur. Görünüm, hesap ve güvenlik, bildirimler ve uygulama bilgileri tek sayfadadır. Tema, dar menü, büyük menü ve tablo yazısı ile açılır bildirim tercihleri Windows profiline atomik olarak yazılır. Hesap şifresi ve çıkış mevcut akışları kullanır. Yönetici mağaza adı, logosu ve iletişim bilgilerine mevcut merkezi sayfadan erişir. Kullanım kılavuzu uygulamaya gömülüdür.

[Önceki Görünüm penceresi](screenshots/premium/before-settings.png) · [Yeni Ayarlar](screenshots/premium/after-settings.png) · [Koyu tema ve kayıt](screenshots/premium/dark-settings.png)

## Seçici doğrulama

Son xUnit koşusunda **1 PASS, 0 FAIL, 0 SKIP**. Aşağıdaki satırlar birden çok senaryoyu kapsayan bu testin kontrolleri ve ayrı işletim kontrolleridir. Önceki koşular sayıya eklenmedi.

| Kontrol | Sonuç | Kanıt |
|---|---|---|
| Release derleme | PASS | 0 hata, 1 DX1000 değerlendirme uyarısı |
| İzole PostgreSQL, API ve gerçek DevExpress | PASS | Yedi rol açıldı. Danışmanın yedi günlük adedi bağımsız satış satırı sorgusuyla, kategori miktarları stok toplamıyla eşleşti. |
| Yetki | PASS | Danışmanın maliyet ve kapsam dışı konum isteği 403 aldı. Stok satırları yetkili konumlarla karşılaştırıldı. Mağaza Ayarları yalnız yöneticide göründü. |
| Hızlı işlemler | PASS | Yeni Satış, Ürün Ara ve Beden Rehberi hedef ekranları açtı. |
| Ürün ve stok | PASS | Windows fare mesajlarıyla tek ve çift tıklama, detay SKU, satış fiyatı, filtre, azalan sıralama, stok fiyat eşleşmesi ve sepete ekleme doğrulandı. Test satışı kesinleştirilmedi. |
| Ayarlar | PASS | Sayfa, gömülü kılavuz, tema değişimi, kayıt, yeni ayar nesnesi ve panel ile dosyadan geri yükleme, okunmuş bildirim filtresi sınandı. |
| Görünüm | PASS | 1366×768 açık pencere ve 1920×1080 koyu WinForms alt penceresi. Fiziksel ekran sınırı nedeniyle geniş yerleşim test penceresinde oluşturuldu. Görüntüler sentetik hesaplarla DrawToBitmap üzerinden alındı. |
| Paket ve yeniden açılış | PASS | Pro, Sunucu ve Akademik Demo kısayol hedefleri 4.17.9. Pro iki farklı işlemde açıldı. İkinci açılış Windows Gezgini ile yapıldı. İki giriş seçeneği açık, İlk Kurulum gizli. HTTPS live ve ready healthy, mağaza ready. |
| Ek kontroller | NOT RUN | İkinci fiziksel cihaz, her DPI kombinasyonu, Visual Studio F5, tam regresyon, gerçek yöneticiyle oturum, parola ve mağaza bilgisi değiştirme, gerçek satış kesinleştirme, yeni bir dış Gemini çağrısı ve ayrı demo kısayolundan giriş. |

İlk derleme denemesinde WFO1000 veren çalışma zamanı geri çağrısı Designer özelliğinden ayrıldı. İlk görsel kontrolde bölünen selamlama, görünmeyen gün etiketleri ve seçili satır kontrastı düzeltildi. Windows ilk geniş pencereyi 1556×884 ile sınırlayınca testin boyut doğrulaması başarısız oldu. İzole alt pencereyle gerçek 1920×1080 ölçüsü doğrulandı. Sunucu konsolu kapatıldıktan sonra eski kabuk Docker konsolunu açamadı. Yeni PowerShell oturumunda normal başlatıcı başarılı oldu. Birleşik ikinci açılış komutu otomatik denetimde engellendi. Gezginden çift tıklama başarılı oldu.

İzole test mağazasını kullanan komutlar aşağıdadır. ShowcaseFact, doğrulanmış yerel test ortamı olmadan atlanabilir.

~~~powershell
dotnet build SmartFashionInventory.slnx -c Release --no-restore -p:Version=4.17.9
dotnet test SmartFashionInventory.Tests -c Release --no-build --no-restore --filter "FullyQualifiedName=SmartFashionInventory.Tests.StaffWinFormsTests.PremiumWorkspace"
dotnet publish SmartFashionInventory/SmartFashionInventory.csproj -c Release --no-build --no-restore -p:Version=4.17.9 -o "$package/Desktop"
dotnet publish SmartFashionInventory.Api/SmartFashionInventory.Api.csproj -c Release --no-build --no-restore -p:Version=4.17.9 -o "$package/Server"
~~~

## Teslim ve geri dönüş

- Kod değişiklikleri StaffDashboard, WorkspaceHome, PersonalSettings, DesktopAppearance, CrimsonTheme, NoticeForm, CatalogWorkspace, ProductCards ve SalesWorkspace bileşenlerini kapsar. Reports, Overview, CatalogService, InventoryQuery, StockService ve sözleşmeler sunucudaki veri kapsamını yönetir. PremiumWorkspaceTests kabul senaryosunu çalıştırır. [Kullanım](USER_GUIDE_TR.md) ve [kurulum](SETUP_GUIDE_TR.md) güncellendi.
- Aynı teslimde daha önce yerel olarak tamamlanan [4.17.7 ve 4.17.8 düzeltmeleri](FINAL_CORRECTIONS_REPORT.md) ve koleksiyon kaynakları da bulunur. Veri ekleme aracı bu çalışmada çalıştırılmadı. Yeni aşama, migration veya gerçek mağazaya test verisi eklenmedi.
- Pro kısayolunu kullanın. 4.17.8 oturumu açık bırakıldı. Güncel paneli görmek için 4.17.9 penceresinden giriş yapın. Geri dönüş gerekirse işlemler bittikten sonra korunan 4.17.8 istemci ve 4.17.7 sunucu kısayollarını birlikte seçin. Eski veritabanı yedeğini çalışan mağazanın üzerine yüklemeyin. DevExpress değerlendirme uyarısı sürüyor.
