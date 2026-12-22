# Mağaza, yönetim, stok ve serbest sohbet · 4.17.12

21 Aralık 2026 · Akademik uygulama düzeltmesi · Yerel doğrulama tamamlandı, kullanıcı incelemesi bekleniyor.

## Ana sayfa

Mağaza yöneticisi **Yönetim** ve **Mağaza** arasında geçiş yapar. Yönetim paneli beş öncelikli göstergeyi, son yedi günlük satış grafiğini, kategori stoklarını, fotoğraflı çok satanları, son hareketleri ve sağda asistan önerisini gösterir. **Sohbet** yapay zekâ ekranını açar. **Tüm göstergeler** diğer ölçümleri korur.

**Mağaza** ortak ekrandır. Erkek, kadın ve çocuk koleksiyonlarının kapakları bu uygulama için üretildi. Desteklenen Windows ayarlarında imleçle hafifçe yakınlaşırlar. Ürün kartları oturumun yetkili kataloğundan gelir. Katalog yetkisi olmayan personel ürün listesi yerine kendi bildirimlerini görür. **Görevim** kişisel rol ekranına döner.

[Önceki panel](PREMIUM_DASHBOARD_REPORT.md) · [Yönetim açık](screenshots/store/management-day.png) · [Yönetim koyu](screenshots/store/management-night.png) · [Vitrin açık](screenshots/store/store-day.png) · [Vitrin koyu](screenshots/store/store-night.png) · [Geniş pencere](screenshots/store/store-wide.png)

## Stok ve görseller

Önceki stok tablosu her SKU ve konumu ayrı satırda fotoğrafla gösteriyordu. Şimdi API, yetkili stokları sayfalama öncesinde model koduna göre gruplar. Stok Durumu ve Kritik Stok'ta tek fotoğraf, beden ve renk için stokta bulunan / tanımlı sayıları, miktar, fiyat ve konum sayısı görünür. Örneğin 3 / 4, tanımlı dört bedenden üçünün aktif ve satılabilir stoğu bulunduğu anlamına gelir. Hedef sayı varsayılmadı. Aynı adı taşıyan farklı model kodları birleştirilmedi. Filtreler modeli bulur, miktar seçili konumlardaki tüm çeşitlerin toplamıdır. Düzeltme ve limit işlemleri için **Beden ve konumları aç** ile ayrıntıya geçilir.

Gerçek mağazada yalnızca okuma ile 648 konum ve SKU bakiyesi, 324 SKU ve 108 model kodu doğrulandı. İki bilinen bozuk örnek görselin içerik özeti dört kayıtla eşleşti. Üçü 64 × 64 piksellik blok görsel, biri ekran görüntüsüydü. Dördünde de aynı kategori, tür ve renkte daha yüksek çözünürlüklü örnek karşılık bulundu. API bu dosyaları yalnızca katalog yetkisi kapsamında temsili olarak sunar. Asıl kayıtlar korunur. Yeni bir özgün fotoğraf yüklendiğinde o görüntü önceliklidir. Gerçek ürünün birebir çekimi oldukları varsayılmamalıdır.

[Model listesi](screenshots/store/models.png) · [Beden ve konum ayrıntıları](screenshots/store/breakdown.png)

## Asistan

Eski akış, hazır konuya uymayan soruları menüye yönlendiriyordu. “Yavaş hareket” ifadesi de hareket defterine gidebiliyordu. Yeni sohbet, serbest Türkçe soruları ve önceki sohbet sorusunu destekler. “Ne yapmalıyım?” yöneticiye yetkili yönetim özetini verir. “Peki geçen ay?” dönemli rapor bağlamını kullanır. Ölçülerden sonra yazılan “pantolun” önceki beden konuşmasını sürdürür. Ürün türü ve reyon belirtilen stok soruları ilgili kayıtlara daraltılır. Satış danışmanının çok satanları kendi kesinleşmiş satışlarıyla sınırlıdır.

Gemini açıkken serbest soru metni, varsa bir önceki sohbet sorusu, görev ve yetkili konu kodları Google'a gidebilir. Kişisel veya gizli bilgi yazılmamalıdır. Yerel filtre bütün hassas metinleri saptayamaz. Kapatmak için **Gemini kullan** işareti kaldırılır. Sağlayıcıya mağaza raporları gönderilmez. Rakamları API hesaplar. Yanıt yorumdur, işlem uygulamaz. Kota, bağlantı veya doğrulama sorunu ayrı bildirilir. Yerel raporlar çalışmayı sürdürür. [Asistan ve yavaş hareket raporu](screenshots/store/assistant.png)

## Doğrulama

| Kontrol | Sonuç | Kanıt |
|---|---|---|
| Release derlemesi ve iki yayın | PASS | 0 hata. DevExpress DX1000 uyarısı sürüyor. |
| Seçili xUnit testleri | 25 PASS, 0 FAIL, 0 SKIP | StoreExperience, ProductGalleryNavigation, PremiumWorkspace, SalesHomeNavigation, CorrectionIntent, GarmentReply, RetailQuestionsRouteToBoundedTopics |
| FreeChatWithSyntheticQuestions | PASS | İlk denemede kombin sorusu ürün raporu seçti. Konu seçimi sınırlandı. Tekrarında canlı Türkçe sohbet yanıtı alındı. |
| StoreFreeChatOverHttps | PASS | Sentetik satış danışmanı, yetkili HTTPS API ve canlı Gemini üzerinden satış geliştirme sorusuna tablosuz yanıt aldı. |
| Son vitrin düzenlemesi | PASS | StoreExperience yeniden çalıştırıldı. Üç reyondan seçim doğrulandı. Tekrar toplam sayıya eklenmedi. |
| Model toplamı ve yetki | PASS | İzole PostgreSQL üzerinde 288 bakiyeden 36 farklı model. Yedişer satırlık sayfalarda adet, beden, renk ve ayrıntı kontrol edildi. Yetkisiz konum ve kâr sorguları reddedildi. Satış danışmanında Yönetim sekmesi görünmedi. |
| Masaüstü ve sunucu | PASS | Pro kısayolu 4.17.12 açtı, iki giriş düğmesi görünür ve etkin. 4.17.12 API canlılık ve hazır olma yanıtları healthy, mağaza ready. |
| Gerçek hesapla giriş ve satış, tüm DPI oranları, ikinci bilgisayar, tam regresyon | NOT RUN | Kullanıcı oturumu ve verileri korundu. Bu düzeltmede seçici test uygulandı. 1366 × 768 ve 1556 × 884 pencere kaydedildi. 1920 × 1080 isteği çalışma alanınca sınırlandı. |

Toplam **27 farklı xUnit vakası başarılı**. Ekran görüntüleri test mağazasından alınmıştır. Ana mağaza hesabı, fotoğraf kayıtları ve veritabanı şeması değiştirilmedi. Ücretli hizmet açılmadı.

## Teknik izler

- Sunucuda Assistant/Conversation, GeminiClient, FitConversation, RetailAssistant, RetailTopics, Operations/RetailReports ve Inventory/ModelStock, CatalogEndpoints, CatalogService, InventoryQuery güncellendi. İstemci ve sunucu ortak InventoryContracts ve RetailAssistantContracts tiplerini kullanır.
- İstemcide HomeHub mevcut rol bileşenlerini bir araya getirir. StaffDashboard, WorkspaceHome, StoreCollections, CatalogWorkspace parçaları, RetailAssistantForm ve kaynak kaydı güncellendi. Veri izinleri sunucuda kalır. Testler StoreExperienceTests ve ilgili stok gezinme senaryolarında yer alır.
- Çalıştırılan komutlar arasında `dotnet build SmartFashionInventory.slnx -c Release --no-restore -p:Version=4.17.12`, `dotnet test SmartFashionInventory.Tests -c Release --no-build --no-restore` (yukarıdaki adlarla sınırlı `--filter`), her proje için `dotnet publish -c Release --no-build --no-restore -p:Version=4.17.12` ve `git diff --check` bulunur. Test ortamı ve bağlantı değerleri belgelenmedi.
- **SmartFashionInventory Pro**, **SmartFashionInventory Sunucu** ve **SmartFashionInventory Akademik Demo** kısayolları güncellendi. Eski pencere açık kaldıysa çalışmalarınızı kaydedip eski pencereyi kapatın ve 4.17.12'yi kullanın. Geri dönüşte önceki istemci 4.17.11 ve sunucu 4.17.10 paketleri ile saklanan kısayollar birlikte kullanılabilir. Veri geri yüklemesi gerekmez.
- Önerilen commit adı `feat: add scoped store dashboard model stock and conversational assistant`. Bu çalışmada commit veya push yapılmadı.
