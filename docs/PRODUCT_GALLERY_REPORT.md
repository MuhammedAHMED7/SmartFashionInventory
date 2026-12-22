# Ürünler ve ana sayfa · Windows istemcisi 4.17.11

21 Aralık 2026 · Akademik arayüz güncellemesi · Yerel doğrulama

## Kurulu sürüm

İncelemede açık Satış Danışmanı Paneli 4.17.8, diğer giriş penceresi 4.17.9, masaüstü hedefi 4.17.10 idi. Mevcut pencereler yeni sürüme kendiliğinden geçmez. Açık iş kaybolmasın diye bu pencereler kapatılmadı. Yeni **SmartFashionInventory Pro** kısayolu doğrudan başlatıldı. Çalışan dosyanın yolu kısayol hedefiyle eşleşti. Windows başlığında 4.17.11 göründü. UI Automation ile Personel Girişi ve Yönetim Girişi görünür ve etkin bulundu.

Pro ve Akademik Demo kısayolları 4.17.11'e yönlendirildi. Mağazanın merkezi API sözleşmesi değişmedi. Çalışan 4.17.10 sunucusu ve sunucu kısayolu korundu. Yerel HTTPS canlılık ve hazırlık durumları healthy, mağaza ready. Önceki paketler ve kısayol yedekleri yerel olarak saklandı. Dönüş için önce açık işlemleri kaydedip 4.17.10 istemci paketini tekrar seçmek yeterlidir. Veritabanında bir geri alma işlemi gerekmez.

## Kullanım ve kapsam

- Satış danışmanı ana sayfasında mevcut asistan sohbetine doğrudan erişim, beden rehberi ve yeni satış yan yanadır. Diğer rollerin ana sayfa kısayollarına da asistan eklendi. Stok önerisi yerel kalır.
- Ürünler varsayılan olarak altı fotoğraflı kart gösterir. Fiyat, SKU, renk, beden ve stok durumu API'den gelir. Kırmızı seçim, fotoğraf üzerinde yakınlaştırma, klavye ile seçim ve çift tıklamayla ayrıntı desteklenir. Tablo ve yönetim komutları korundu.
- Sağ panel kayıtlı model ve renk seçeneklerine göre bedenleri günceller. Stokta olmayan bedenler devre dışıdır. Seçilen konum, fiyat ve miktar satış ekranında tekrar doğrulanır. Sepete aktarım satış onayı oluşturmaz.
- CatalogWorkspace görünüm ve filtre durumunu, ProductCards kart yerleşimini ve sınırlı görsel önbelleğini, CatalogPhoto yakınlaştırmayı yönetir. Mevcut DevExpress kontrolleri, Designer, yetki ve kayıt akışları kullanıldı. Sunucuya yeni uç nokta, şema, bağımlılık veya Gemini çağrısı eklenmedi.
- Dokunulan alanlar masaüstü InventoryUi, IdentityUi/StaffDashboard, Presentation/SalesHome, SalesUi, Program, ServerConnectionForm ve ilgili Windows testleridir. Önceki 4.17.10 ana sayfa çalışması korunmuştur.

## Gerçek Windows görüntüleri

İzole PostgreSQL test mağazasının örnek ürün ve kullanıcıları gösterilir. Kartlar gerçek kayıtlara bağlıdır. Taslaktaki ürün ve fiyatlar mağazaya eklenmedi.

![Ürünler açık tema](screenshots/gallery/products-day.png)
![Ürünler koyu tema](screenshots/gallery/products-night.png)

[1920×1080 pencere](screenshots/gallery/full-night.png) · [Ana sayfa ve asistan](screenshots/gallery/home-ai.png) · [Yönetici görünümü](screenshots/gallery/manager.png) · [Kullanım](USER_GUIDE_TR.md)

## Seçici kontrol

Son ortak xUnit koşusu 3 PASS / 0 FAIL / 0 SKIP, 46,46 saniye. Gerçek Windows kontrolleri, test API'si ve ayrı akademik PostgreSQL test veritabanı kullanıldı. Yönetici düzenleme pencereleri kayıt yapılmadan kapatıldı.

| Kontrol | Sonuç | Gözlem |
| --- | --- | --- |
| Release | PASS | 0 derleme hatası. İstemci derlenirken DevExpress DX1000 uyarısı devam ediyor. |
| ProductGalleryNavigation | PASS | Asistanı açma, iki tema, altı fotoğraf, 1366×768 ve 1920×1080 test pencereleri, tek/çift tıklama, beden, miktar, sepet, fiyat sıralama ve sınırı, sayfalama, temizleme, kart/tablo, yönetici ekleme ve düzenleme. Renk geçişi ve tükenen beden için yalnızca görünüm katmanına geçici varyantlar verildi. |
| SalesHomeNavigation | PASS | Arama, SKU, ana sayfa ürünleri, kasa kuyruğu, kritik stok, tema ve bağlantı göstergesi. |
| PremiumWorkspace | PASS | Yedi rol, maliyet ve konum kısıtları, satış, tablo, stok, ayarlar ve yeniden açılış. |
| Yerel Pro kısayolu | PASS | Başlık, gerçek yürütülebilir dosya ve iki etkin giriş yolu doğrulandı. Demo için yalnız hedef dosya sürümü doğrulandı. |
| Gerçek hesapla oturum ve satış, canlı Gemini sorgusu, tüm DPI değerleri, ikinci cihaz ve tam regresyon | NOT RUN | Kişisel hesaba ve gerçek işlemlere girilmedi. Değişiklik arayüz kapsamındaydı. Full HD ikinci bir fiziksel cihazı temsil etmez. |

İlk denemelerde Designer serileştirme hatası, denetimlerin üst panele eklenme sırası ve dar alandaki sayaç yerleşimi düzeltildi. Azalan fiyat denemesinde ilk altı kayıt aynı fiyatı taşıdığı için ilk ve son fiyatın farklı olacağı varsayımı geçersizdi. Test artık iki yönü de API'nin sıralı ürün kimlikleri ve fiyatları ile karşılaştırır.

Yerel test ortamı doğrulanmış ve geçici test yetkileri süreçte hazırken kullanılan komutlar aşağıdadır. Bu komutlar herhangi bir parola içermez.

```powershell
dotnet build SmartFashionInventory.slnx -c Release --no-restore -p:Version=4.17.11
dotnet test SmartFashionInventory.Tests -c Release --no-build --no-restore --logger 'console;verbosity=detailed' --filter 'FullyQualifiedName=SmartFashionInventory.Tests.StaffWinFormsTests.ProductGalleryNavigation|FullyQualifiedName=SmartFashionInventory.Tests.StaffWinFormsTests.SalesHomeNavigation|FullyQualifiedName=SmartFashionInventory.Tests.StaffWinFormsTests.PremiumWorkspace'
```
