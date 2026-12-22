# SmartFashionInventory Pro · Menü uygulaması 4.17.13

22 Aralık 2026 · Mevcut akademik uygulama · Windows yerel doğrulaması · Öğrenci tarafından onaylandı

## Windows ekranları

Kullanıcılar ve veriler ayrı test mağazasına aittir.

| Görünüm | Açık tema | Koyu tema |
|---|---|---|
| Mağaza | [Vitrin](screenshots/studio/shop-day.png) | [Vitrin](screenshots/studio/shop-night.png) |
| Yönetim | [Panel](screenshots/studio/manager-day.png) | [Panel](screenshots/studio/manager-night.png) |
| Ürünler | [Kartlar](screenshots/studio/products-day.png) | [Kartlar](screenshots/studio/products-night.png) |
| Satış | [Sepet](screenshots/studio/basket-day.png) | [Sepet](screenshots/studio/basket-night.png) |

## Kapsam

24 tasarımın işlevsel karşılıkları mevcut DevExpress WinForms ekranlarına uygulandı. İki tema aynı yetkili ekranları kullanır. Genel mağaza, yönetim ve satış ana sayfaları, ürün ve üç ayrı koleksiyon, stok ve talepler, satın alma, tedarikçiler, satış sepeti, kasa, iadeler, çalışanlar, onay, rapor, asistan, mağaza, bildirim, kişisel tercihler, hesap, beden rehberi ve çıkış yer alır. Ek görünümler kasa ana sayfası, satıcı talepleri ve yönetici satış takibidir.

- Ürün kartlarının seçimi, stokta model bazında toplam ve varyant ayrıntıları korundu. Sepet kartı güncel fiyat ve konum için yetkili satış aramasını kullanır. Kart seçimi otomatik satış yapmaz. Görsel seçici için katalog ve stok okuma yetkileri gerekir.
- Stok, talepler, satın alma ve raporlardaki genel bilgiler yetkili tüm konumların özetidir. Liste filtreleri ayrı çalışır. Rapor eğrisi son 7 günü gösterir. Kategori grafiği en az iki kategoride görünür.
- Özet panelleri görünür tablo alanlarından üretilir. Asistan kısayolları sunucunun izin verdiği konuları kullanır. Serbest soru girişi korunur.
- Tasarım birebir piksel kopyası değildir. Örnek ürün, metrik ve durumların yerini yetkili kayıtlar alır. Dar pencerelerde yardımcı paneller gizlenebilir. Ayrıntılar, ödeme, iade, onay ve beden önerisinde mevcut adımlar ve ayrı pencereler korunmuştur. Uygulamada tanımlanmamış ödeme seçenekleri, örnek kişiler, stok hedefleri ve desteklenmeyen bildirim anahtarları eklenmedi.
- Sunucu kodu, veri modeli, rol kuralları, parolalar ve mağaza verileri bu çalışmada değiştirilmedi. Önceki yerel çalışma korunmuştur.

## Dosyalar ve yapı

- Presentation — Studio.cs, CollectionBanner.cs, CrimsonTheme.cs, HomeCards.cs, HomeHub.cs, WorkspaceHome.cs. Ortak düğme, gösterge ve çizimler WinForms ve DevExpress bileşenleriyle kapsüllendi.
- IdentityUi — StaffDashboard.cs ve StudioShell.cs aynı sınıfın parçalarıdır. StaffUi.cs, ApprovalCenter.cs, StaffManagementForm.cs, PersonalSettings.cs, StoreForms.cs.
- InventoryUi — CatalogWorkspace.cs, CatalogWorkspace.Details.cs, ProductCards.cs.
- TransferUi/StockRequestsForm.cs, PurchaseUi/PurchaseWorkspace.cs, SalesUi/SaleCartForm.cs, SalesUi/SalesWorkspace.cs, SalesUi/SizeGuideForm.cs.
- OperationsUi — NoticeForm.cs, ReportForm.cs, RetailAssistantForm.cs.
- SmartFashionInventory.Tests — StudioScreensTests.cs, CrimsonDesktopTests.cs. Belgeler — bu rapor, SETUP_GUIDE_TR.md ve PROGRESS.md.

## Testler ve düzeltmeler

**15 farklı test PASS, 0 kalıcı FAIL, 0 SKIP.** Sonuçlar test başına en son çalıştırmaya aittir. Tüm geçmiş paket yeniden çalıştırılmadı. Testler Windows üzerinde, ayrı akademik PostgreSQL ve sentetik hesaplarla veya yalıtılmış yanıtlarla yapıldı. İlk turda 9/9, sonraki grupta 6/7, sepet testi ayrılıp düzeltmeler yapıldıktan sonra son grupta 3/3. Yinelenenler toplamda bir kez sayıldı. Otomatik karşılaştırma her pikseli kapsamaz.

- PASS · `StudioScreens`
- PASS · `ProductGalleryNavigation`
- PASS · `SalesHomeNavigation`
- PASS · `PremiumWorkspace`
- PASS · `StoreExperience`
- PASS · `KeyboardBarcodeAndReceiptDocumentWorkOnRealWinForms`
- PASS · `PurchasingWorkspaceLoadsOrdersAndSupplierPages`
- PASS · `TransferWorkspaceShowsRowsAndAppliesTheTransitFilter`
- PASS · `OperationsFormsRenderAndFilterNoticesAndReports`
- PASS · `CrimsonAppearancePreservesPreferencesContrastAndDesignerConstructors`
- PASS · `PremiumThemeSwitchesPersistAndKeepsEntryActionsReachableAtViewportBudgets`
- PASS · `EntryStudioAdaptsToThemesMotionAndReadiness`
- PASS · `EntryCredentialsUseExistingStaffAndOwnerRoutes`
- PASS · `LongDocumentReferenceCanBeReadAndSelectedFromTheActualControls`
- PASS · `StudioBasket`

- İlk derlemedeki WFO1000, geçici görünüm durumunun tasarımcıya serileştirilebilir özellik olarak tanıtılması nedeniyle oluştu. Durum dahili alan oldu. Eski tercih testi iki JSON alanı bekliyordu. Şimdi tam olarak StoreName, Dark, Compact, LargeText ve Toasts alanlarının varlığı ve başka alan bulunmadığı sınanıyor.
- Çıkış kontrastı, hesap başlığı, uzun metinler ve sepet fiyatları incelendi. Sepet tablosu kapta kalan genişliğe sabitlendi. SKU, beden ve renk ürün hücresinin ikinci satırına alındı. İlk tıklamanın sepeti boş tuttuğu, ekle eyleminin tek satır oluşturduğu, fiyat sütunlarının bulunduğu ve tablonun sınırı aşmadığı doğrulandı.
- Yedi rol, maliyet ve konum sınırı, 288 bakiyenin 36 modelde korunması, koleksiyon, tek/çift tıklama, sıralama, fiyat, barkod, tema ve yeniden açılış kontrol edildi. 1366×768 ve seçili 1920×1080 pencereleri sınandı.
- Windows üzerinde görüntülenen formlardan üretilen 27 çift PNG, yerel inceleme dizininde saklandı. Sekiz örnek bu belgeye eklendi.
- NOT RUN — gerçek kullanıcıyla oturum ve işlem, gerçek para veya stok hareketi, canlı Gemini çağrısı, ikinci bilgisayar, tüm fiziksel DPI oranları, Visual Studio tasarımcısının elle açılması ve tam regresyon. Tasarımcı testi form kurucularını denetler. DX1000 değerlendirme lisansı uyarısı sürüyor.

## Derleme ve yerel kurulum

- `dotnet build SmartFashionInventory.slnx -c Release --no-restore -p:Version=4.17.13` — PASS, 0 hata, 1 DX1000.
- `dotnet test SmartFashionInventory.Tests -c Release --no-build --no-restore --filter …` — üstteki StaffWinFormsTests metotlarının tam adlarıyla seçili gruplar. Yerel kanıt klasöründe verify.log, final.log ve retest.log bulunur.
- `dotnet publish SmartFashionInventory/SmartFashionInventory.csproj --no-build --no-restore -c Release -p:Version=4.17.13` — yerel Desktop klasörüne yayımlandı. Manage-Desktop.ps1 Install ile yalnızca Pro güncellendi. Kurulu DLL özeti yayımla eşleşiyor. 4.17.12 paketi ve eski kısayolun yedeği saklandı.
- Start-LocalStore.ps1 ile mevcut 4.17.12 API açıldı. HTTPS hazır uç noktası healthy, mağaza durumu ready. Masaüstünden Pro bağlantısı açıldığında sürüm 4.17.13.0, pencere yanıt veriyor. Windows erişilebilirlik ağacında Personel Girişi, Yönetim Girişi, Kaydol ve Şifremi Unuttum etkin, İlk Kurulum yok.
- Geri dönüş gerekirse uygulama kapatılıp yetkili yerel ortamda `./tools/Manage-Desktop.ps1 -Action SelectVersion -Version 4.17.12 -LocalEvaluation` kullanılır. Veri geri yüklemek gerekmez. Sunucu ve Akademik Demo kısayolları korunmuştur.
