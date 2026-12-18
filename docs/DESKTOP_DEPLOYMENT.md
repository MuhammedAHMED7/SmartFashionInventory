# SmartFashionInventory Pro · Windows çalıştırma ve dağıtım

## Mağaza sahibinin ilk kurulumu

İlk ana yönetici hesabını mağaza sahibi kendisi oluşturur. Özel ve etkileşimli sunucu konsolundan tek kullanımlık kod alma, gerçek hesabı oluşturma ve PostgreSQL durumunu doğrulama adımları [İlk Kurulum kılavuzunda](FIRST_RUN_OWNER_TR.md) açıklanır.

## Günlük kullanım

Masaüstündeki **SmartFashionInventory Pro** kısayoluna çift tıklayın. Bağlantı hazır olduğunda **Personel Girişi** ve **Yönetim Girişi** açılır. Yeni çalışan başvurusu **Personel Girişi** ekranındaki **Kaydol** seçeneğindedir. İlk açılışta yönetici henüz kurulmadıysa **İlk Kurulum** görünür. Bağlantı kesilirse uygulama kendiliğinden yeniden dener. **Bağlantıyı Kontrol Et** ile hemen tekrar deneyebilirsiniz. Kurulu istemcide bağlantı adresi, port ve teknik hata ayrıntıları son kullanıcıya gösterilmez.

**Yapay Zekâ Asistanı** çalışması için Phase 16 istemcisiyle uyumlu merkezi API paketini kullanın. Kurulumdan sonra rol panelinden asistanı açın. Yerel raporlar Gemini anahtarı olmadan çalışır. [Gemini ve asistan kurulumu](GEMINI_SETUP_TR_AR.md)

Çalışan bilgisayarlarında Visual Studio, Docker ve PostgreSQL gerekmez. Cihazların her biri aynı mağaza sunucusuna HTTPS üzerinden bağlanır. PostgreSQL ve Gemini bilgileri yalnız sunucuda kalır. Hesap, rol ve konum denetimleri API tarafından uygulanır.

## Dağıtım önkoşulları

- Windows x64 istemci için güncel .NET 10 Desktop Runtime, merkezi Windows x64 sunucu için güncel ASP.NET Core Runtime 10 ve yönetim betikleri için PowerShell 7 gerekir. Derleme makinesi .NET 10 SDK ve yetkili DevExpress paket kaynağını kullanır. [Microsoft Windows Service kılavuzu](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/windows-service?view=aspnetcore-10.0)
- Üretimde mağazanın DNS adıyla eşleşen ve tüm istemciler tarafından güvenilen bir HTTPS sertifikası kullanın. Sunucunun PostgreSQL erişimini ve personel ağının yalnız API'ye erişimini ağ kurallarıyla sınırlandırın. Geliştirme sertifikasını dağıtmayın.
- İç değerlendirme paketlerini yalnız izinli ortamda kullanın. Çalışanlara veya müşterilere dağıtım öncesinde geliştirici lisansını, DevExpress yeniden dağıtım hükümlerini ve bileşen listesini doğrulayın. Paket imzalama ve dağıtım kabulü ayrıca doğrulanır. [DevExpress WinForms lisans koşulları](https://www.devexpress.com/Support/EULAs/winforms-controls.xml)

## Phase 17 yerel değerlendirme paketi

`4.17.0` istemci ve merkezi API ayrı yayımlama dizinleri ve dosya sağlama toplamlarıyla hazırlanır. Masaüstü kısayolu istemci sürümünü seçer. Host kurulum ve güncelleme adımlarını aşağıdaki yetkili sunucu bölümünden izleyin. Mevcut mağaza veritabanı ve kullanıcı hesabı korunur; yeni cihaz kurulumu mevcut API'yi HTTPS üzerinden kullanır. Önceki istemci sürümü geri dönüş için saklanır. [Son kabul raporu](PHASE_17_REPORT.md)

## Paket hazırlama

Yetkili derleme makinesinde, Git çalışma ağacı dışında yeni ve boş iki yayın dizini seçin. Aynı sürüm numarasıyla farklı derlemeler yayınlamayın.

~~~powershell
dotnet restore SmartFashionInventory.slnx
dotnet publish ./SmartFashionInventory/SmartFashionInventory.csproj -c Release --self-contained false -o $desktopPublish
dotnet publish ./SmartFashionInventory.Api/SmartFashionInventory.Api.csproj -c Release --self-contained false -o $apiPublish
~~~

Güvenilir kanal ve bağımsız sağlama toplamı kullanarak doğrulanmış paketi dağıtın. Mağazaya özel ayarlar, sertifikalar, veri tabanı dosyaları ve kişisel veriler paketlere eklenmez. Lisanslı bileşenleri DevExpress koşullarına göre ayrıca doğrulayın.

## Merkezi Windows sunucusunu bir kez hazırlama

1. Ayrı bir PostgreSQL sunucusu veya bu Windows sunucusunda merkezi bir PostgreSQL kurulumu hazırlayın. Şema ve çalışma rolünü ayırın. Yetkili operatör mevcut verinin yedeğini ve geri yüklemeyi ayrı hedefte doğrular. Hizmet başlangıcı migration veya seed çalıştırmaz. [PostgreSQL kılavuzu](POSTGRESQL_SETUP.md)
2. Yükseltilmiş PowerShell 7 ile `./tools/Manage-HostService.ps1 -Action Initialize` çalıştırın. Bu işlem `%ProgramData%\SmartFashionInventory\Server` dizinini yönetici ve SYSTEM için yazılabilir, hizmetin `LocalService` hesabı için okunabilir kılar. `appsettings.json` ve sertifika dosyalarını bu korumalı dizinde hazırlayın. Sertifika ve ayar dosyalarının devralınan erişim izinlerini doğrulayın. Örnek yer tutucuları makinede güvenli biçimde değiştirin. Bağlantı dizesini, parolaları ve sertifikayı Git dışında tutun.

   ~~~json
   {
     "ConnectionStrings": { "InventoryV3": "" },
     "Kestrel": {
       "Endpoints": {
         "Https": {
           "Url": "https://0.0.0.0:443",
           "Certificate": { "Path": "C:/ProgramData/SmartFashionInventory/Server/store-tls.pfx", "Password": "" }
         }
       }
     }
   }
   ~~~

3. API paketini kurup hizmeti başlatın. Durum ile birlikte mağaza DNS adresinden `/health/live` ve `/health/ready` için `healthy` yanıtını denetleyin. Uygulama sunucu ayrıntılarını yalnız yetkili operatörün tanı kanallarında tutar. Windows Event Viewer üzerinden hizmet olaylarını inceleyin.

   ~~~powershell
   ./tools/Manage-HostService.ps1 -Action Install -Version 4.14.0 -PublishedDirectory $apiPublish
   ./tools/Manage-HostService.ps1 -Action Start
   ./tools/Manage-HostService.ps1 -Action Status
   ~~~

4. Yeni mağazanın sahibi, yalnız yetkili sunucudaki özel ve etkileşimli konsolda, merkezi ayar dizinine geçip operatör komutuyla süreli kurulum kodu çıkarır. Müşteri verisi ve kodlar ekran kaydına eklenmez. İstemcide **İlk Kurulum** ekranına kendi kodunu girer, yönetici hesabını oluşturur ve kurtarma kodunu güvenli yerde saklar. [İlk kurulum](PHASE_13_REPORT.md)

   ~~~powershell
   Push-Location (Join-Path $env:ProgramData 'SmartFashionInventory/Server')
   try {
       & (Join-Path $env:ProgramFiles 'SmartFashionInventory/Server/4.14.0/SmartFashionInventory.Api.exe') auth-admin issue-setup-code
   } finally { Pop-Location }
   ~~~

## Personel cihazını kurma, güncelleme ve kaldırma

1. Cihaz yöneticisi, yükseltilmiş PowerShell 7 ile yalnız mağaza HTTPS adresini makine düzeyinde kaydeder. Personel bu alanı uygulamada değiştiremez. Ayar olmazsa yönetilen istemci genel bir Türkçe yöneticiye başvurma mesajı gösterir.

   ~~~powershell
   ./tools/Set-DesktopServer.ps1 -ApiBaseUrl 'https://magaza.example'
   ~~~

2. Her Windows kullanıcısı kendi oturumunda istemci paketini kurar. Kısayol ve sürüm kullanıcının profilindedir. Geliştirici ayarlarıyla yalıtılmış yerel değerlendirmede `-LocalEvaluation` seçeneği kullanılır.

   ~~~powershell
   ./tools/Manage-Desktop.ps1 -Action Install -Version 4.14.0 -PublishedDirectory $desktopPublish
   ~~~

3. Yeni sürüme geçmek için uygulamayı kapatıp onaylı paketi `Install` ile yeni sürüm numarasına kurun. Eski paket seçilerek kısayol geri alınabilir veya onarılabilir. Kaldırma yalnız kurulu sürümleri ve bu kısayolu siler. Kullanıcı tercihleri, merkezi veri ve makine bağlantı ayarı korunur.

   ~~~powershell
   ./tools/Manage-Desktop.ps1 -Action SelectVersion -Version 4.14.0
   ./tools/Manage-Desktop.ps1 -Action Uninstall
   ~~~

4. API güncellemesinde bakım penceresi açın, istemci uyumluluğunu ve yedeği doğrulayın, `Stop` ardından yeni paket için `Install` ve `Start` çalıştırın. Bir önceki API sürümünün şema ile uyumlu olduğunu doğrularken önceki sürüm numarasını `Install` ile seçin. `Stop` ve `Remove` yalnız Windows hizmet kaydını kaldırır. Sunucu ayarlarını, kurulu paketleri ve PostgreSQL verisini korur.

Phase 14'ün gerçek yerel sonuçları, Windows hizmeti kabulü ve dağıtım sınırları [Phase 14 raporunda](PHASE_14_REPORT.md) yer alır.
