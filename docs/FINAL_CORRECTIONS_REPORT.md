# Fashion mağazası · Son kullanıcı kabul düzeltmeleri

<a id="4178"></a>
## 4.17.8 · Crimson Noir Cream giriş ekranı

20 Aralık 2026 · Windows masaüstü istemcisi. Karşılama ve personel/yönetici girişi aynı ortalanmış kartı, mağaza markasını ve iki stüdyo arka planını kullanıyor. Dört kıyafet ayrı hızlarda hareket ediyor. Windows hareket tercihi, duraklatma ve pencere durumu dikkate alınıyor. Giriş ekranında eski sol panel kaldırıldı. Kullanıcı adı, şifre ve eylemler gerçek DevExpress denetimleridir.

- [Gündüz](screenshots/entry/day.png) · [Gece](screenshots/entry/maximized.png) · [Küçük pencere](screenshots/entry/small.png)
- [Personel](screenshots/entry/staff.png) · [Yönetim](screenshots/entry/owner-full.png) · [Çevrimdışı](screenshots/entry/offline.png)

**Uygulama.** Program.cs, ServerConnectionForm.cs ve IdentityUi/StaffEntryForms.cs yeni Presentation/EntryScene.cs ve EntryAction.cs bileşenlerini kullanır. Üç özgün PNG, istemci projesinde gömülü kaynaktır. Arka plan ve denetimler ayrı çizilir. İlk incelemede küçük pencerede örtülen uygulama adı ve yuvarlak düğmelerin köşeleri düzeltildi.

**PASS** · Release derlemesi sıfır hata, DX1000 uyarısı. Dört hedefli xUnit testi geçti, başarısız ve atlanan test yok.

| Test | Kapsam |
|---|---|
| EntryStudioAdaptsToThemesMotionAndReadiness | Gerçek WinForms penceresinde iki tema, hareket ve duraklatmada kare karşılaştırması, iki giriş yolu, Escape, geri dönüş, şifre maskeleme ve boş giriş. Yükleme, ilk kurulum, çevrimdışı durum ve yeniden deneme için benzetilmiş HTTP yanıtları |
| EntryCredentialsUseExistingStaffAndOwnerRoutes | İzole PostgreSQL ve HTTPS API ile örnek personel ve yönetici oturumları, başarılı giriş sonrası parolanın temizlenmesi ve çıkış |
| PremiumThemeSwitchesPersistAndKeepsEntryActionsReachableAtViewportBudgets | Tema kaydı, alanlar arasında odak geçişi, karşıtlık ve düğmelere erişim |
| ConnectionActionsFitAtTheMinimumWindowSize | En küçük pencere sınırları |

1366×768 ve 1920×1080 için %100, %125 ve %150 ölçeklere karşılık gelen pencere boyutları sınandı. **NOT RUN** · Fiziksel monitör ve Windows DPI ayarlarının değiştirilmesi, tam regresyon ve gerçek kullanıcıyla oturum açma.

**Yayın.** İstemci 4.17.8 yerel değerlendirme dizinine kuruldu. SmartFashionInventory Pro kısayolunun dosya özeti kontrol edilip uygulama kısayoldan açıldı. Giriş seçenekleri hazır ve mevcut 4.17.7 API sağlık denetimi başarılı. Bu değişiklikte kullanıcı verileri, mağaza ayarları ve API sözleşmeleri değiştirilmedi. Geri dönüş için önceki istemci korunuyor. Gerektiğinde proje kökünden PowerShell ile `./tools/Manage-Desktop.ps1 -Action SelectVersion -Version 4.17.7 -LocalEvaluation` kullanılabilir.

<a id="4177"></a>
## 4.17.7 · Reyonlar ve beden takibi

20 Aralık 2026 · Başlangıç sürümü `9e1f384`

**Sohbet.** Kıyafet listesi yalnızca tam yazıma göre eşleştiği için “pantolun” bir önceki sorunun devamı sayılmıyordu. Tanınmayan yanıt da ölçüleri siliyordu. Sunucu Türkçe ve sade Latin yazımlarını, yaygın pantolon ve tişört yazım hatalarını, yeni ürün türlerini ve bel çevresini ayırt ediyor. İstemci açıklama gereken bir yanıtta ölçüleri koruyor. Yeni Sohbet geçmişi temizliyor. Gerçek satış danışmanı ekranında izole kullanıcıyla “Benim boyum 160 ve 60kiloyum bana hangi beden uyummlu olur” → “pantolun” → “Bel çevrem 74 cm” akışı doğrulandı. [Yerel yanıt](screenshots/corrections/trousers.png) yaklaşık S veya M önerdi. Kesin beden marka ve kalıba bağlıdır.

**Katalog.** Önceki varsayılan ad sırası aynı ceketin farklı bedenlerini ilk satırlara yığıyordu. Ürünler ekranı artık seçili konum ve filtreler içindeki her aktif türden önce bir örnek listeliyor. Kullanıcı seçimiyle fiyat, ad ve SKU sırası korunuyor. [İzole Windows testi](screenshots/corrections/department.png) önceki altı türü taşıyan ayrı test mağazasında yapıldı.

Her reyona 12 yeni tür eklendi. Üç özgün görsel sayfasından 36 model, her biri S, M, L, XL olmak üzere 144 görselli SKU hazırlandı. AKD2- kayıtları akademik örnektir. Her birine merkez depoda 8 ve ilgili reyonda 6 adet açılış hareketi işlendi. Şifreli PostgreSQL yedeği bellekte açılarak içerik özeti ve pg_restore ile doğrulandı. `tools/Add-FashionCollection.ps1` önce ayrı kopyada, sonra yerel Fashion mağazasında çalıştı. İkinci çalıştırmalar kayıt eklemedi. Günlük kullanımda yeniden çalıştırmayın.

| Fashion | Önce | Sonra |
|---|---:|---:|
| Tür / reyon | 6 | 18 |
| Model / reyon | 24 | 36 |
| Toplam SKU / aktif | 180 / 179 | 324 / 323 |
| Görsel | 180 | 324 |
| Eldeki / rezerve / kullanılabilir | 5.763 / 15 / 5.748 | 7.779 / 15 / 7.764 |
| Hareket / bakiye farkı | 534 / 0 | 822 / 0 |

Önceki ürün, fotoğraf ve stok satırları karşılaştırıldı. 100 satışın sayısı ve brüt toplamı, tek yönetici ve arşiv durumu korundu. Mevcut rol ve konum denetimleri devam ediyor.

**PASS** · Release derleme (DX1000 uyarısı sürüyor). İlk testlerde “tshirt” kuralının “sweatshirt” ile çakışması ve test penceresinin klavye odağı düzeltildi. Sonuçlar 11 GarmentReply, 4 CorrectionIntent ve 1 CorrectionWindows olmak üzere 16 PASS, 0 FAIL, 0 SKIP. Windows testinde reyon, gerçek kart ve tablo, klavye ve sohbet kontrol edildi. API ve istemci 4.17.7, canlılık ve hazırlık healthy. Önceki 4.17.6 yerel sürümü korunuyor. Eski sürümü seçmek eklenen verileri kaldırmaz.

**NOT RUN** · Bu düzeltmede canlı Gemini çağrısı, tam regresyon, ikinci cihaz ve tüm DPI kombinasyonları tekrarlanmadı. Giriş tasarımı sadece öneridir. Giriş kodu değişmedi.

## 4.17.6 · Önceki kabul kaydı

20 Aralık 2026 · Windows · 4.17.6 · Başlangıç sürümü `beb5eb4`

Bu kayıt akademik uygulamaya yapılan düzeltmeleri ve doğrulama kanıtlarını kapsar. Yeni aşama açılmadı. Dönem raporu ve sunum hazırlanmadı.

## 1. Katalog ve ürün yönetimi

Fashion'daki 36 SKU'nun 32'sinde görsel yoktu. Diğer mağazanın örnek verileri bu kayıtları tamamlamıyordu. Kartın alt bileşenleri tıklamayı aynı şekilde işlemiyor, tablo odağı ve kart seçimi tutarlı görünmüyordu. Alış fiyatı düzenleme ve güvenli kaldırma için API ve arayüz eksikleri vardı.

- Üç özgün ImageGen sayfasındaki 36 kıyafet fotoğrafı kategori, ürün türü ve renkle eşleştirildi. Aynı modelin bedenleri fotoğrafı paylaşabilir. 360 piksel PNG'ler PostgreSQL'de saklanıyor. Mevcut dört görsele dokunulmadı. Ayrıntı alanında daha büyük önizleme bulunuyor.
- Fotoğraf, metin ve kart yüzeyi aynı SKU'yu seçiyor. Kırmızı çerçeve, zemin ve onay işareti önceki karttan kalkıyor. Tablo odağı, ok tuşları ve görünüm değişimi aynı seçimi izliyor.
- Model grubu StyleCode ile belirleniyor. Ürün ve varyant komutlarında işlem birimi seçili SKU. Ürün Türü alt kategoriyi temsil ediyor. Düzenleyici ad, kategori, tür, marka, beden, renk, SKU, barkod, alış ve satış fiyatı ile PNG'yi destekliyor. Alış fiyatını yalnızca yönetici okuyup değiştirebilir.
- Fotoğrafı kaldırma ve ürünü silme ayrı onay gerektiriyor. Önce varsa görsel kaldırılıyor. Sunucu yetkiyi ve kayıt sürümünü denetliyor. Kullanılmamış SKU silinebilir. Stok veya belge geçmişi bulunan SKU için arşivleme öneriliyor. API işlem ve denetim kaydını birlikte tutuyor. Gerekli PostgreSQL yetkileri [kurulum belgesinde](POSTGRESQL_SETUP.md).

## 2. Fashion kayıtları ve mutabakat

Önceki hazırlık yalnızca bağımsız demo mağazasını doldurmuştu. Bu kez önce yerel Fashion yedeği alındı ve izole kopyaya geri yüklenerek prova yapıldı. Aktarım öncesinde yazma trafiği durduruldu. Güncel yedeğin özeti ve pg_restore kataloğu kontrol edildi. Yedekler Windows kullanıcı korumasıyla depo dışında tutuluyor.

Örnek işlemler izole API üzerinden üretildi. `tools/Import-FashionSamples.py` doğrulanmış kaynaktan tek PostgreSQL işlemiyle aktardı. Mevcut stok satırları karşılaştırıldı, yeni hareketler sırasıyla uygulandı. İkinci çalıştırma `fashion-sample-v1` işaretini bulup veri yazmadan çıktı. Bu araç incelenen başlangıç verisine özeldir. Günlük kurulumda çalıştırmayın.

| Fashion kontrolü | Aktarım sonrası PostgreSQL sonucu |
|---|---|
| Modeller ve SKU | 72 model, 180 SKU, 179 aktif, 1 önceden arşivli, 180 görsel |
| Kasa | 100 tamamlanmış satış ve 100 fiş, 10 yeni bekleyen + 1 mevcut talep |
| İade | 24 onaylı, 3 reddedilmiş, 3 bekleyen |
| Tutarlar | 123.930,00 TL brüt − 20.296,00 TL onaylı iade = 103.634,00 TL net |
| Stok | 936 mevcut + 4.827 örnek = 5.763 adet. 15 rezerve, 5.748 kullanılabilir |
| Stok kontrolü | 360 ürün-konum satırı, 48 satır eşikte veya altında. 534 harekette 0 aritmetik hata, 0 bakiye farkı |
| Tedarik | 30 stok talebi, 20 sevkiyat, 8 tedarikçi, 15 sipariş, 10 mal kabul |
| Personel | 5 bekleyen başvuru. Tek gerçek yönetici korundu. Örnek işlem sahipleri oturum açamaz |
| Bildirimler | 475 olay işlendi, hata yok. Tüm alıcılarda 5 okunmuş, 618 okunmamış. Yalnızca beş yeni örnek satış bildirimi okundu işaretlendi |

30 Eylül–20 Aralık 2026 arasındaki örnekler on tarih grubuna dağıtıldı. Toplamlar tüm dönem içindir. Panodaki tarih filtresi sonucu değiştirir. **AKD-** ürünlerinin işlemleri gerçek mağaza raporlarına dahildir. Önceki arşiv kararını ve kasa talebini korumak için yaklaşık hedeflerden iki sapma var. Ayrı demo ve Neon değiştirilmedi.

## 3. Beden danışmanlığı ve Gemini

“Uygun gelir” ifadesindeki “gelir” sözcüğü tek başına kâr raporunu tetikliyordu. Ayrıca beden rehberi satıcıyla sınırlıydı. Gemini seçeneği önceki yerel rapor yönlendirmesinin sonucunu her zaman değiştirmiyordu.

Boy, kilo, beden ve giysi bağlamı artık finansal eşleşmeden önce değerlendiriliyor. Yönetici de beden danışmanlığı alabiliyor. Sunucu diğer satış ve konum yetkilerini koruyor. Gemini sınırlı konu ve beden seçenekleri üzerinde çalışıyor. Ham müşteri mesajı, mağaza kayıtları ve SQL erişimi verilmiyor. Uygun ürünler sunucunun yetkili sorgusundan geliyor. Ölçü ve giysi bağlamı sohbet penceresinde tutuluyor. **Yeni Sohbet** bunları temizliyor.

**Canlı test** · Mevcut ücretsiz yapılandırmayla iki istek yapıldı. Yönetici rolündeki test kullanıcısı “Benim boyum 185 cm ve kilom 80 kg. Benim için hangi beden uygun gelir?” diye sordu. Asistan giysi türünü istedi. “Gömlek” yanıtından sonra önceki ölçüleri kullanarak yaklaşık **L veya XL** önerdi, göğüs ölçüsü istedi ve stok alternatiflerini gösterdi. İki yanıtta da kaynak Gemini AI idi. Finansal tablo açılmadı. Beden önerisi garanti değildir. Faturalandırma açılmadı.

Kaynak etiketi kullanılan yolu gösteriyor. Kesinti benzetiminde yerel değerlendirme sunuldu. Rapor önizlemesi yalnızca raporlar için açılıyor. Otomatik İngilizce sütunlar kaldırıldı. Enter gönderir, Shift+Enter satır ekler.

## 4. Windows kanıtları

Önceki ekranlar bir önceki sürümün izole demosundandır. Kullanıcının hatalı finans yanıtının özgün görüntüsü mevcut değildi. Yeni ekranlar kişisel hesaplar yerine izole test kullanıcılarıyla alındı. Yukarıdaki mutabakat doğrudan Fashion verisidir.

| Alan | Önce | Sonra |
|---|---|---|
| Katalog | [Koleksiyon](screenshots/refinement/collection.png) | [Açık kart](screenshots/corrections/cards.png) · [Koyu kart](screenshots/corrections/cards-dark.png) · [Açık tablo](screenshots/corrections/table.png) · [Koyu tablo](screenshots/corrections/table-dark.png) |
| İşlemler | [Pano](screenshots/refinement/dashboard.png) | [Pano](screenshots/corrections/dashboard.png) · [Satış](screenshots/corrections/sales.png) · [İade](screenshots/corrections/returns.png) · [Rapor](screenshots/corrections/report.png) |
| Asistan | [Yönlendirme](screenshots/refinement/live-routing.png) | [Yönetici](screenshots/corrections/fit-0.png) · [Satıcı](screenshots/corrections/fit-3.png) · [Canlı Gemini](screenshots/corrections/live.png) |

## 5. Doğrulama ve sınırlar

Release derlemesi `dotnet build SmartFashionInventory.slnx -c Release --no-restore -p:Version=4.17.6` **PASS**, sıfır hata. DevExpress DX1000 uyarısı sürüyor. Hedefli xUnit sonuçları **9 PASS, 0 FAIL, 0 SKIP**. İzole örnek hazırlığı PrepareUniversityStore ayrıca PASS.

| Test | Sonuç ve kapsam |
|---|---|
| CorrectionIntent | 4 PASS · iki beden sorusu, gelir ve beden-renk analizi |
| CorrectionProductLifecycle | PASS · HTTPS ile ürün, varyant, fiyat, görsel ekleme/değiştirme/kaldırma, arşivleme, etkinleştirme, güvenli silme, yetkisiz işlem ve yeniden başlatma sonrası kalıcılık |
| CorrectionWindows | PASS · gerçek DevExpress 1366×768, kart tıklama olayı, klavye, iki tema, pano ve PostgreSQL karşılaştırması, satış, iade, iki rol, takip, yeni sohbet, satış ve stok analizi |
| FittingLiveConversation | PASS · gerçek sağlayıcı ile iki mesaj |
| FittingOutageUsesLocalAdvice | PASS · sağlayıcı kesintisi benzetimi |
| CatalogInventoryAndCorrectionsAreScopedAtomicAndIdempotent | PASS · ilk denemede atlandı, ayrı PostgreSQL hazırlandıktan sonra çalıştırıldı |

**NOT RUN** · Windows dosya seçici ve silme onayının uçtan uca fiziksel tıklaması, gerçek yönetici parolasıyla oturum, ikinci cihaz, Visual Studio F5 ve tam regresyon. CRUD kanıtı API düzeyindedir. Kart tıklaması kontrol olayı üzerinden çalıştırıldı. Tüm DPI kombinasyonları ve mevcut dört özel görselin içerikleri ayrıca incelenmedi.

**Kullanım** · Sunucu hazır değilse SmartFashionInventory Sunucu'yu, ardından SmartFashionInventory Pro'yu açın. Yönetim Girişi üzerinden mevcut hesabınızı kullanın. Masaüstü kısayolları güncellendi. Çalışan API ve istemci 4.17.6. HTTPS canlılık ve hazırlık kontrolleri sağlıklı. Önceki 4.17.5 dosyaları korundu. Geri dönüşte istemci ve sunucuyu birlikte seçin. Sürüm değişikliği verileri geri almaz. Yeni işlemleri silmemek için eski yedeği doğrudan çalışan mağazaya yüklemeyin.
