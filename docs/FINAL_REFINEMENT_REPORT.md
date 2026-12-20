# SmartFashionInventory Pro · Akademik uygulama iyileştirmeleri

**20 Aralık 2026 · Yerel Windows paketi 4.17.5 · 12 hedefli xUnit vakası geçti.** Phase 00–17 onayı korundu. Yeni aşama açılmadı. Bu belge teknik çalışma ve doğrulama kaydıdır. Dersin biçimsel dönem raporu ve slaytları daha sonra hazırlanacak.

## Gösterime başlama

1. Docker Desktop Linux motorunu hazır duruma getirin. **SmartFashionInventory Akademik Demo** kısayolunu bir kez açın. Visual Studio veya komut satırı gerekmez.
2. **Atölye Moda · Demo** yazısını kontrol edin. Görev listesinden seçim yapın, **Yönetim Girişi** veya **Personel Girişi** üzerinden **Giriş Yap** düğmesine basın. Demo gerçek parolanızı istemez.
3. Yöneticiyle **Onay Merkezi**, **Ürünler** ve **Yapay Zekâ Asistanı** bölümlerini açabilirsiniz. Oturumu kapatıp **Kasiyer** seçerseniz **Kasa** sırasında örnek satışlar görünür. İşlemler demo mağazasında kalıcıdır. Gösterimden önce kayıtları tüketmeyin veya demo adını değiştirmeyin.
4. Günlük mağaza için ayrı **SmartFashionInventory Sunucu** ve **SmartFashionInventory Pro** kısayollarını kullanın. Kurulum tamamlandığı için yönetici oluşturmayın. [Kurulum](SETUP_GUIDE_TR.md) · [Kullanım](USER_GUIDE_TR.md) · [Gösterim akışı](DEMO_SCRIPT_TR.md)

![Üniversite için ayrılmış mağaza ve görev seçimi](screenshots/refinement/demo.png)

## Gözlenen sorunlar ve düzeltmeler

| Alan | Neden ve yapılan değişiklik |
|---|---|
| Beyaz kısayol | Paketli kurucu ile Windows Gezgini yerel uygulama dizinini farklı yollardan görebiliyordu. Hedef ve simge aynı çözümlenmiş EXE yoluna bağlandı. Dosya özeti ile geri okunan kısayol denetleniyor. Siyah, krem ve kırmızı askı simgesi 10 boyutlu ICO, EXE ve ortak form kaynağında kullanılıyor. |
| Açılış | Teknik bağlantı ekranının yerini mağaza adı, varsa logosu, tema ve giriş seçenekleri aldı. Bağlantı arka planda denetleniyor. Kesintide anlaşılır uyarı ve **Yeniden Dene** görünüyor. **Şifremi Unuttum**, personele ve sahibine korumalı kurtarma yolunu gösterir. Herkese açık parola sıfırlama eklenmedi. |
| Klavyenin hazır soru üretmesi | Odak soru seçicisinde kalıyor, seçim olayı metni değiştiriyor ve tek satırlı alan çok satırlı girişi desteklemiyordu. Artık odak çok satırlı yazma alanına geçer. Öneri yalnız **Soruyu Ekle** ile aktarılır. Enter tek gönderim, Shift+Enter satır sonudur. İstek sürerken ikinci gönderim engellenir. |
| Sohbet ve rapor | Oturum içindeki son 80 ileti, yeni sohbet, kopyalama, iptal, tablo önizlemesi ve uygun raporlarda PDF kaydı eklendi. Dışa aktarma sunucuda yeniden yetkilendirilir. Her yanıt tablo içermez. |
| Kategori ve görevler | **Erkek**, **Kadın**, **Çocuk** kartları yetkili konumlardaki farklı model sayılarını gösterir. Seçim, üzerine gelme, simgeler ve alt türler mevcut katalog üzerinde çalışır. Fiyat kuruş olarak filtrelenir. Beden, renk, marka, stok ve konum filtreleri korunur. Satış Danışmanı adı kullanılır. Rol kimlikleri değişmedi. |
| Yönetici geçmişi | **Onay Merkezi** bekleyen, onaylanan, reddedilen ve tüm işlemleri 25 satırlık sayfalarda sunar. Tür, talep tarihi, durum ve metinle filtreleme, talep eden, görev, konum, karar veren, tarih, açıklama ve detay görünümü eklendi. Çalışan, satış, iade, satın alma, stok düzeltme, transfer, mal kabul ve reyon teslimi mevcut PostgreSQL kayıtlarından okunur. Kararlar özgün iş akışında verilir. |
| Rapor yetkisi | Eski çalışma rolünde bölüm tablosunu okuma yetkisi yoktu. İlk teşhiste yalnız izole demoda okuma verildi. Son kod, bölüm kimliğini ve erişilebilir reyon adlarını yetkili konumlardan gruplar. Gerçek veritabanına ek yetki veya migration uygulanmadı. |

WinForms sunum ve etkileşimi, API iş kararlarını, sözleşmeler taşınan veriyi kapsar. Yeni okuma sorguları ortak kimlik ve konum denetimlerini kullanır. Testlerde enjekte edilen saat geçmiş işlemleri tarihlendirir. Normal istemcide sistem saati geçerlidir.

## Gerçek Gemini ve sınırlar

**PASS** · WinForms'ta “Bu ay hangi parçalar en çok tercih edilenler arasında?” sorusu klavyeden gönderildi. Ücretsiz proje üzerinden tek canlı yönlendirme denemesinde Gemini en çok satanlar konusunu seçti. Sunucu yetkili PostgreSQL raporunu açtı ve 30 uygun SKU gösterdi. [Canlı yanıt](screenshots/refinement/live-routing.png). Ücretli hizmet açılmadı.

Yönlendirme, sözlükteki kavramları ve izin verilen konu kodlarını kullanır. Ham soru, personel kaydı veya veritabanı erişimi modele verilmez. Desteklenmeyen ya da belirsiz sorularda açıklama istenir. Yetkiler ve sayılar sunucu tarafından belirlenir. Diğer rol testlerinde sağlayıcı devre dışı bırakılarak gerçek yerel API ve PostgreSQL kullanıldı. Bu testler yedi ayrı Gemini çağrısı olarak sayılmadı.

## Demo veri mutabakatı

| Ölçüm | Doğrulanan başlangıç değeri |
|---|---|
| Katalog | 3 ana kategori, her birinde 20 model, toplam 180 SKU ve 180 görsel kaydı. 15 ürün tipinin yapay zekâ ile üretilen temsili fotoğrafları varyantlarda tekrar kullanılır. |
| Satış | 30 Eylül–20 Aralık 2026 arasında 10 tarih grubu, 100 tamamlanmış satış, 100 fiş, 10 kasa bekleyeni, iade öncesi toplam 92.770,00 TL. |
| Satın alma ve iade | 8 tedarikçi, 15 sipariş, 20 sevkiyat, kısmi ve nihai teslimler, 10 iade talebi. Onay, ret ve bekleme örnekleri mevcut. |
| Stok | 360 konum bakiyesi, toplam 6.302 adet, eşik ve altında 30 satır. 521 hareketin önceki değer, değişim ve sonuç eşitliğinde 0 hata. Geçersiz rezervasyon veya negatif bakiye yok. |
| Kimlik | 7 etkin sentetik görev hesabı ve 2 ek başvuru kaydı. Bildirimler mevcut. Gerçek hesaplar kopyalanmadı. |

Örnek ürünlerin açılış hareketlerinden sonraki işlemler API iş akışları üzerinden yapıldı. Test satış satırlarının fiyat toplamlarını, satış, iade ve mal kabul hareket miktarlarını ve her stok satırının tüm hareket zincirini uzlaştırdı. İkinci hazırlama aynı doğrulanmış mağazayı bulup ekleme yapmadan döndü. Yeniden açılış verileri sıfırlamaz.

Gerçek mağaza çalışmaya başlarken mevcut kalıcı birimi üzerindeki konteyner kapalıydı. Aynı konteyner başlatıldı. Salt okunur başlangıç ve sonuç ölçümleri **1 yönetici, 1 sahiplik, 1 ayar kaydı, 72 stok satırı, 936 adet** olarak eşleşti. Yeni gerçek yönetici, kurulum sıfırlaması veya gerçek mağazada deneme satışı yapılmadı. Neon ve diğer projelerin veritabanlarına dokunulmadı. Demo ayrı etiket, volume, veritabanı ve yerel HTTPS süreci kullanır. DPAPI kayıtları kaynak paketine girmez.

## Test kanıtı

Seçici test politikası uygulandı. Sonuçlar vaka başına son geçerli çalıştırmayı sayar. Önceki 43 test tekrarlanmadı.

| xUnit kapsamı | PASS | Doğrulama |
|---|---:|---|
| `RetailQuestionsRouteToBoundedTopics` | 6 | Türkçe ifadeler, stok, tedarik, beden ve desteklenmeyen istek |
| `PremiumThemeSwitchesPersistAndKeepsEntryActionsReachableAtViewportBudgets` | 1 | Tema ve giriş işlemlerine erişim |
| `PrepareUniversityStore` | 1 | Ayrı veri hazırlığı, tekrar çalıştırma ve bakiye zinciri |
| `UniversityRecordsRemainScopedAndReconcile` | 1 | Yetki reddi, sekiz sorgu tipi, metin/tarih/durum, dördüncü satış sayfası, belirsiz soru, önceki ay, PDF başlığı ve yeniden başlatma sonrası 100 satış |
| `ReviewUniversityScreens` | 1 | 7 rol, 50 menü ziyareti, 4 geçmiş sekmesi, kategori, fiyat ve fotoğraf, açık/koyu sohbet, kesinti ve otomatik yeniden bağlantı |
| `UniversityGeminiKeyboardRoundTrip` | 1 | Gerçek sağlayıcı, sıradan tuşlar, Shift+Enter ve tek Enter gönderimi |
| `PackagedShowcaseAuthenticatesEachDemoRole` | 1 | Kurulu paketin yerel API süreci, görev seçimi, korumalı hesaplarla 7 giriş/çıkış ve rapor seçenekleri |
| **Toplam** | **12** | **0 FAIL, 0 SKIP** seçilen son sonuçlarda |

- **PASS** · Restore ve Release derlemesi. Tam uygulama derlemesinde 0 hata ve 1 DX1000 değerlendirme uyarısı görüldü. Son artımlı test derlemesi 0 hata, 0 uyarı verdi. Lisans koşulları devam ediyor.
- **PASS** · Visual Studio kapalıyken gerçek masaüstü kısayolları açıldı. Windows Gezgini'nin Masaüstü görünümünde üç simge ve görev çubuğu kontrol edildi. [Windows kabuğundan okunan simge](screenshots/refinement/desktop-icon.png). İki HTTPS hizmetinde de canlılık ve hazır olma yanıtları sağlıklıydı. Normal mağazada iki giriş yolu açık, kurulum gizliydi. Demo kapatılınca ona ait API durdu.
- **PASS** · Çevrimdışı uyarısı ve otomatik yeniden bağlanma izole API durdurulup başlatılarak sınandı. 1366×768 gerçek form ve 1920×1080 yerleşim alanı 96 DPI'da incelendi. İkinci boyutta WinForms yerleşim paneli çizildi.
- **İlk denemeler** · Başlangıç rol etiketi, hazır katalog değerleri, rapor okuma yetkisi, pencere ile sayfa ayrımı, tablo içermeyen özette PDF beklentisi ve sekme yükleme zamanlaması sorunları giderildi. İlk PDF denemesi arayüz iş parçacığı dışında takıldı. STA üzerinde tekrar geçti. Bir filtre sıfır test seçti ve toplama alınmadı. İlk başarısız demo hazırlığının boş ve kapalı ortamı silinmedi. Windows betik ilkesine takılan günlük başlatma yerine derlenmiş uygulama kullanıldı.
- **NOT RUN** · İkinci fiziksel cihaz, gerçek Full HD monitör ve farklı fiziksel DPI seviyeleri. Bu turda Designer/F5, tam regresyon, yedi ayrı canlı Gemini çağrısı, gerçek mağazada oturum açıp işlem yapma, işletim sistemi panosuna kopyalama ve dosya kaydetme diyaloğunun uçtan uca testi yapılmadı. Stok düzeltme sorgusu boş veriyle çalıştı, dolu düzeltme örneği sınanmadı. Önceki kabul sonuçları ayrı tutuldu.

Başlıca komutlar aşağıdadır. Testler farklı zamanlarda tekil filtrelerle ve özel yerel test profiliyle çalıştırıldı. Sağlayıcıya bağlı test açık izin ve ücretsiz proje ister.

~~~powershell
dotnet restore SmartFashionInventory.slnx
dotnet build SmartFashionInventory.slnx -c Release --no-restore -p:Version=4.17.5
./tools/Prepare-AcademicDemo.ps1 -Showcase
dotnet test SmartFashionInventory.Tests/SmartFashionInventory.Tests.csproj -c Release --no-build --no-restore --filter 'FullyQualifiedName~ReviewUniversityScreens'
dotnet test SmartFashionInventory.Tests/SmartFashionInventory.Tests.csproj -c Release --no-build --no-restore --filter 'FullyQualifiedName~PackagedShowcaseAuthenticatesEachDemoRole'
git diff --cached --check
~~~

## Görsel karşılaştırma

| Alan | Önce | Sonra |
|---|---|---|
| Karşılama | [Bağlantı ekranı](screenshots/phase15/light/server-connection.png) | [Açık](screenshots/refinement/welcome.png) · [Koyu](screenshots/refinement/welcome-dark.png) · [Kesinti](screenshots/refinement/offline.png) |
| Hesap | [Personel](screenshots/phase15/light/personnel-login.png) | [Personel](screenshots/refinement/staff.png) · [Yönetim](screenshots/refinement/owner.png) · [Kaydol](screenshots/refinement/registration.png) |
| Ürünler | [Önceki kartlar](screenshots/phase15/light/products-cards.png) | [Açık](screenshots/refinement/collection.png) · [Koyu](screenshots/refinement/collection-dark.png) |
| Asistan | [Önceki görünüm](screenshots/phase16/manager.png) | [Sohbet](screenshots/refinement/chat-1.png) · [Koyu](screenshots/refinement/chat-1-dark.png) · [Canlı](screenshots/refinement/live-routing.png) |
| Onay Merkezi | [Çalışanlar](screenshots/phase15/light/staff-management.png) | [Bekleyen](screenshots/refinement/history-0.png) · [Onaylanan](screenshots/refinement/history-1.png) · [Reddedilen](screenshots/refinement/history-2.png) · [Tümü](screenshots/refinement/history-3.png) |

[37 görselin dizini](screenshots/refinement) · [Pano](screenshots/refinement/dashboard.png) · [Kasa](screenshots/refinement/cashier.png) · [Satışlar](screenshots/refinement/sales.png) · [Depo](screenshots/refinement/warehouse.png) · [Satın alma](screenshots/refinement/purchases.png) · [Raporlar](screenshots/refinement/reports.png) · [Bildirimler](screenshots/refinement/notifications.png). Sohbet dosyalarında 1–7 sırasıyla yönetici, yardımcı, reyon, satış danışmanı, kasiyer, depo ve satın almayı gösterir. Tüm yayımlanan mağaza görselleri sentetiktir.

## Değişen dosyalar

- **İstemci** · `SmartFashionInventory.csproj`, `Program.cs`, `ServerConnectionForm.cs`, `Assets/SmartFashionInventory.ico`, `Configuration/ShowcaseSession.cs`, `Services/StaffApiClient.cs`, `Presentation/{CrimsonIcons,CrimsonTheme,DesktopLayout}.cs`, `IdentityUi/{StaffEntryForms,StaffDashboard,ApprovalCenter}.cs`, `InventoryUi/CatalogWorkspace.cs`, `OperationsUi/RetailAssistantForm.cs`, `SalesUi/{SaleRequestForm,SaleReceiptForm,SalesWorkspace}.cs`.
- **API ve sözleşmeler** · `SmartFashionInventory.Api.csproj`, `Program.cs`, `Infrastructure/AcademicShowcase.cs`, `Assistant/{GeminiClient,RetailAssistant,RetailTopics}.cs`, `Identity/{StaffEndpoints,StaffRules,ApprovalHistory}.cs`, `Inventory/{CatalogEndpoints,CatalogService,InventoryQuery}.cs`, `Operations/Reports.cs`, `ApprovalContracts.cs`, `InventoryContracts.cs`.
- **Testler** · `SmartFashionInventory.Tests.csproj`, `Showcase.png`, `ShowcaseTests.cs`, `RefinementTests.cs`, `DesktopLaunchTests.cs`, `OwnerAcceptanceTests.cs`, `PremiumDesktopTests.cs`, `RetailAssistantTests.cs`, `StaffWinFormsTests.cs`, `StoreSetupTests.cs`.
- **Paketleme ve belgeler** · `.gitignore`, `tools/{Manage-Desktop,Prepare-AcademicDemo,Install-Showcase}.ps1`, `README.md`, `docs/{PROGRESS,FINAL_REFINEMENT_REPORT,SETUP_GUIDE_TR,USER_GUIDE_TR,DEMO_SCRIPT_TR}.md`, `docs/screenshots/refinement/`.

## Sınırlar ve geri dönüş

Geçmişte saklanmayan karar açıklamaları uydurulmaz. Başvurularda istenen görev, diğer işlemlerde çalışanın güncel görevi gösterilir. Sohbet geçmişi pencere kapatılınca silinir. Tarihli demo sabit kalır. İleride boş bir dönem seçilirse Eylül–Aralık 2026 aralığına dönün. Gemini ücretsiz kota ve internet erişimine bağlıdır.

Önceki masaüstü istemcisi ve sunucu paketi korundu. Geri dönüş gerekirse uygulamaları kapatıp yerel sürüm seçicisinden 4.17.1 istemciyi seçin ve saklanan 4.17.2 sunucu kısayoluna dönün. PostgreSQL birimlerini ve mağaza kayıtlarını değiştirmeyin. Kaynak ZIP'inde çalıştırılabilir DevExpress dağıtımı, kişisel ayarlar, veritabanı veya kimlik bilgisi yer almaz. Yeni makine için yetkili bağımlılıklar gerekir.
