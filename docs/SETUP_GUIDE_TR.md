# Kurulum ve Çalıştırma Kılavuzu

## Kurulu mağaza istemcisi

1. Yerel mağaza bilgisayarında Docker Desktop'ı açın. Mevcut `sfi-v3-dev` konteynerinin çalıştığını kontrol edin ve durmuşsa aynı konteyneri başlatın. Kalıcı volume'u koruyun.
2. API henüz çalışmıyorsa **SmartFashionInventory Sunucu** (yerel API 4.17.12) kısayolunu açın. Mevcut API hazırsa bu adımı atlayın. Sunucu kısayolu yerel PostgreSQL dışındaki yapılandırmayı reddeder.
3. **SmartFashionInventory Pro** (4.17.13) kısayolunu açın. **Hoş Geldiniz** ekranında mağaza adı geldiğinde giriş yapın. Kurulu mağazada ilk kurulum düğmesi gizli kalır.
4. Uygulamayı normal şekilde kapatın. Sunucuya ihtiyaç yoksa kendi sunucu konsolunu kapatabilirsiniz. Günlük çalıştırmada Visual Studio gerekli değildir. Bu bilgisayarda iki kısayol da Visual Studio kapalıyken açıldı. DevExpress değerlendirme bildirimi görünürse ürünün normal kapatma düğmesiyle devam edin. Lisans koşulları geçerlidir.

Yetkili PowerShell çalıştırma ortamında önceden derlenen yerel API için `./tools/Start-LocalStore.ps1` aynı yerel konteyneri ve HTTPS API'yi denetleyip gerektiğinde başlatabilir. Çalıştırma ilkesi kısıtlı Windows ortamında doğrudan yerel EXE kısayollarını kullanın. Çalıştırma ilkesi veya HTTPS güvenini gevşetmeyin.

Fashion için [kabul düzeltmeleri](FINAL_CORRECTIONS_REPORT.md) uygulanmıştır. Günlük kullanımda veri hazırlama ve aktarım komutu çalıştırmayın. [Güncel ekranlar](MENU_DESIGN_REPORT.md) için Pro istemcisi 4.17.13, mağaza API’si 4.17.12 kullanılır. Giriş penceresinde ve görev panelinin başlığında 4.17.13 görünür. Ayrı Akademik Demo kısayolu bu değişikliğe dahil değildir. Açık bir eski sürüm yeni kısayol seçildiğinde kendiliğinden güncellenmez. Eski sürüm açıksa işlemleri bitirip uygulamayı kapattıktan sonra güncel sunucu ve istemci kısayollarını kullanın. Şema değişikliği gerekmez.

## Akademik gösterim

Windows 10/11, Visual Studio 2026 (.NET masaüstü ve ASP.NET geliştirme), .NET 10 SDK ve Desktop Runtime, DevExpress WinForms 26.1.7 için yetkili NuGet erişimi, Git, PowerShell 7 ve Docker Desktop gerekir. Demo PostgreSQL 16 imajı kullanır. Kayıt, lisans ve özel paket erişimini DevExpress hesabınızdan sağlayın. [DevExpress lisansı](https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key)

**Bu bilgisayarda günlük kullanım.** Docker Desktop Linux motoru hazırken **SmartFashionInventory Akademik Demo** kısayolunu açın. Aynı anda tek demo penceresi kullanın. **Atölye Moda · Demo** ekranında görev seçin, yönetim veya personel yolundan **Giriş Yap** düğmesine basın. Parola yazmanız gerekmez. Normal mağaza sunucusunu açmanız gerekmez. Oturumu kapatarak başka görev seçebilirsiniz. Çıkışta yalnız demoya ait API kapanır. Veriler adlandırılmış Docker biriminde korunur. Yeniden başlatma eski işlemleri silmez.

### Başka bir yetkili geliştirme bilgisayarında tek seferlik hazırlama

Bu adımlar kaynak ZIP'ini yeni bir Windows profili altında derlemek içindir. Önce Docker Desktop, `desktop-linux` bağlamı, yerel HTTPS güveni ve yetkili paket kaynağı hazır olmalıdır. PowerShell 7'de çözüm kökünden çalıştırın. Var olan paket klasörünün üzerine yazmayın. Kaynak paketi bir Windows kurulum programı değildir.

~~~powershell
dotnet restore SmartFashionInventory.slnx
dotnet dev-certs https --trust
dotnet build SmartFashionInventory.slnx -c Release --no-restore -p:Version=4.17.13
./tools/Prepare-AcademicDemo.ps1 -Showcase -NoBuild
$package = Join-Path $env:LOCALAPPDATA 'SmartFashionInventory/refinement/4.17.13'
if (Test-Path -LiteralPath $package) { throw 'Bu sürüm daha önce hazırlandı.' }
dotnet publish SmartFashionInventory/SmartFashionInventory.csproj -c Release --no-build -p:Version=4.17.13 -o "$package/Desktop"
dotnet publish SmartFashionInventory.Api/SmartFashionInventory.Api.csproj -c Release --no-build -p:Version=4.17.13 -o "$package/Server"
./tools/Install-Showcase.ps1 -Package $package
~~~

Her adımın başarıyla tamamlandığını kontrol edin. Hazırlık yalnızca yeni etiketli yerel PostgreSQL konteynerine migration ve örnek veri uygular. Aynı doğrulanmış `showcase.local` kaydı bulunduğunda tekrar veri eklemez. Hazırlama yarıda kesilirse ilgili test günlüğünü yerelde inceleyin. Başka bir veritabanını veya volume'u temizlemeyin. Eski Phase 12 örnek kurulumunun `latest.local` kaydı ayrıdır.

Kurulum, Windows kullanıcısına bağlı DPAPI kayıtlarını yerel paket dizininde ayırır. Bu dizini, kısayolları veya test günlüklerini paylaşmayın. Çalıştırıcı demo etiketini, birimi ve yerel portu doğrular. Demo API adresi `https://localhost:7247` olup normal API ayrı olarak `https://localhost:7147` kullanır. Erişim sorunu varsa Docker motorunu, boş portu ve sertifika güvenini denetleyin. Çalıştırma ilkesini veya HTTPS doğrulamasını devre dışı bırakmayın.

## Geliştirme ve yayın ortamı

- Geliştirme PostgreSQL veritabanını ayırın. Şema sahibi, migration hesabı ve yetkileri sınırlı API çalışma rolü oluşturun. Kurulum rehberindeki SQL yetkilerini uygulayın. Migration ve seed API'nin CLI komutlarıyla ayrı ayrı çalışır. Normal API başlangıcında çalışmaz. [PostgreSQL kurulum komutları](POSTGRESQL_SETUP.md)
- Visual Studio'da `SmartFashionInventory.slnx` açın. API için **Manage User Secrets** içinde `ConnectionStrings:InventoryV3` ayarlayın. Çözüm başlangıç profilinde **Phase 03 - HTTPS and WinForms** seçip F5 ile açın. Standart geliştirme API'si `https://localhost:7147`. Yalnız API'yi açmak için `dotnet run --project SmartFashionInventory.Api --launch-profile "Phase 02 HTTPS"` kullanın. İstemciye sadece `SFI_API_BASE_URL` verilir.
- Geliştirme HTTPS sertifikası yalnız yerel senaryoda kullanılır. LAN ya da yayında sunucu adı için güvenilen bir sertifika, uygun güvenlik duvarı ve sınırlı ağ erişimi yapılandırın. API sırlarını sunucuya özel yetkili secret store üzerinden verin. PostgreSQL portunu istemcilere açmayın. Windows Service kurulumu ve dağıtım hakları ayrı onay gerektirir. [Dağıtım mimarisi](ARCHITECTURE.md)
- [Gemini ayarları](GEMINI_SETUP_TR_AR.md) yalnız sunucudadır. Yeni kurulumda sağlayıcı kapalıdır. Faturalandırması kapalı proje ve anahtar doğrulanmışsa son kurulum komutuna `-UseFreeGemini` eklenebilir. Anahtarı komuta veya istemciye yazmayın.

## Yedekleme ve teşhis

Yedekte `pg_dump -Fc`, geri dönüş provasında ayrı bir boş veritabanına `pg_restore --exit-on-error --no-owner --no-privileges` kullanın. Yetkileri yeniden uygulayın ve satır, kısıt, envanter ve sağlık karşılaştırmasını yapın. Kopyaları şifreli ve erişimi kısıtlı saklayın. [Doğrulanmış geri dönüş](PHASE_11_REPORT.md) · [PostgreSQL pg_restore](https://www.postgresql.org/docs/16/app-pgrestore.html)

| Belirti | Kontrol |
|---|---|
| Paket geri yükleme başarısız | .NET 10 SDK, yetkili DevExpress kaynağı ve mevcut lisans. `DX1000` değerlendirme uyarısı akademik demo ortamında ayrıca kayıtlıdır. |
| Live yanıtlıyor, ready 503 | API parolası, hedef izole veritabanı, çalışma rolü ve migration geçmişi. Gizli değerleri paylaşmadan sunucu günlüğündeki hata türüne bakın. |
| TLS doğrulanmıyor | İstemci saatini, sertifika güven zincirini ve URL ile sertifika adının uyumunu kontrol edin. |
| İstemci bağlantısı yok | Hedef API URL'sini, HTTPS portunu, iki sağlık ucunu ve varsa güvenlik duvarını doğrulayın. |
| Demo yeniden hazırlanacak | Hazırlama betiği yeni bir konteyner ve volume ayırır. Önceki volume otomatik silinmez. |
