# Kurulum ve Çalıştırma Kılavuzu

## Kurulu mağaza istemcisi

Günlük kullanımda **SmartFashionInventory Pro** masaüstü kısayolunu açın. İlk bağlantı, yeniden deneme ve yönetici kurulumu uygulama içinden yönetilir. Yönetilen Windows istemcisi merkezi API'yi kullanır. Merkezi hizmet ve istemci kurulumu, sertifika, güncelleme ve kaldırma [masaüstü dağıtım kılavuzunda](DESKTOP_DEPLOYMENT.md) açıklanır.

## Akademik gösterim

Windows 10/11, Visual Studio 2026 (.NET masaüstü ve ASP.NET geliştirme), .NET 10 SDK ve Desktop Runtime, DevExpress WinForms 26.1.7 için yetkili NuGet erişimi, Git, PowerShell 7 ve Docker Desktop gerekir. Demo PostgreSQL 16 imajı kullanır. Kayıt, lisans ve özel paket erişimini DevExpress hesabınızdan sağlayın. [DevExpress lisansı](https://docs.devexpress.com/GeneralInformation/405494/trial-register/set-up-your-dev-express-license-key)

```powershell
dotnet --info
docker version
dotnet restore SmartFashionInventory.slnx
dotnet dev-certs https --trust
dotnet build SmartFashionInventory.slnx --no-restore
./tools/Prepare-AcademicDemo.ps1
./tools/Start-AcademicDemo.ps1
```

Hazırlama betiği her seferinde benzersiz etiketli PostgreSQL 16 konteyneri, volume ve yalnızca loopback'e açık bir bağlantı noktası oluşturur. Mevcut geliştirme veritabanına başvurmaz. Yedi migration, sentetik başlangıç stoğu ve uçtan uca gösterim verileri, ayrı migration ve çalışma rolleriyle uygulanır. Docker imajı makinede önceden bulunuyorsa hazırlama ağ bağlantısı gerektirmez. API ve WinForms `https://localhost:7247` üzerinden çalışır. Sağlık uçlarını `/health/live` ve `/health/ready` adreslerinde kontrol edin. Pencere kapanınca başlatılan API sona erer. Kalıcı Docker volume korunur.

Yetkili yerel Windows kullanıcısı, demo için oluşturulan hesapları aşağıdaki komutlarla yalnız kendi konsolunda çözebilir. Ekran paylaşımı ve transkripsiyon kapalı olmalıdır. Belgede veya ekran görüntüsünde bu çıktıya yer vermeyin. Dosyaya veya panoya aktarmayın. Bu, DPAPI ile aynı Windows kullanıcısına bağlıdır.

```powershell
$demo = Join-Path $env:LOCALAPPDATA 'SmartFashionInventory/academic-demo'
$tag = (Get-Content (Join-Path $demo 'latest.local') -Raw).Trim()
$record = Get-Content (Join-Path $demo "$tag.dpapi.json") -Raw | ConvertFrom-Json
$account = $record.staff | Where-Object username -eq 'Demo.Yonetici'
$account.username
[Net.NetworkCredential]::new('', (ConvertTo-SecureString $account.secret)).Password
```

Diğer sentetik roller için `$record.staff.username` listesinden kullanıcı adını seçin. Yerel profil biçimi için [hazırlama betiğine](../tools/Prepare-AcademicDemo.ps1) bakın. Her demo için yeni parolalar üretilir. Gerçek mağaza yöneticisi kurulumu için ayrı [Phase 03 prosedürünü](PHASE_03_REPORT.md) izleyin.

## Geliştirme ve yayın ortamı

- Geliştirme PostgreSQL veritabanını ayırın. Şema sahibi, migration hesabı ve yetkileri sınırlı API çalışma rolü oluşturun. Kurulum rehberindeki SQL yetkilerini uygulayın. Migration ve seed API'nin CLI komutlarıyla ayrı ayrı çalışır. Normal API başlangıcında çalışmaz. [PostgreSQL kurulum komutları](POSTGRESQL_SETUP.md)
- Visual Studio'da `SmartFashionInventory.slnx` açın. API için **Manage User Secrets** içinde `ConnectionStrings:InventoryV3` ayarlayın. Çözüm başlangıç profilinde **Phase 03 - HTTPS and WinForms** seçip F5 ile açın. Standart geliştirme API'si `https://localhost:7147`. Yalnız API'yi açmak için `dotnet run --project SmartFashionInventory.Api --launch-profile "Phase 02 HTTPS"` kullanın. İstemciye sadece `SFI_API_BASE_URL` verilir.
- Geliştirme HTTPS sertifikası yalnız yerel senaryoda kullanılır. LAN ya da yayında sunucu adı için güvenilen bir sertifika, uygun güvenlik duvarı ve sınırlı ağ erişimi yapılandırın. API sırlarını sunucuya özel yetkili secret store üzerinden verin. PostgreSQL portunu istemcilere açmayın. Windows Service kurulumu ve dağıtım hakları ayrı onay gerektirir. [Dağıtım mimarisi](ARCHITECTURE.md)
- Gemini sunucu anahtarı için [Türkçe ve Arapça yönergeyi](GEMINI_SETUP_TR_AR.md) izleyin. AI kapalıyken diğer iş akışları çalışır.

## Yedekleme ve teşhis

Yedekte `pg_dump -Fc`, geri dönüş provasında ayrı bir boş veritabanına `pg_restore --exit-on-error --no-owner --no-privileges` kullanın. Yetkileri yeniden uygulayın ve satır, kısıt, envanter ve sağlık karşılaştırmasını yapın. Kopyaları şifreli ve erişimi kısıtlı saklayın. [Doğrulanmış geri dönüş](PHASE_11_REPORT.md) · [PostgreSQL pg_restore](https://www.postgresql.org/docs/16/app-pgrestore.html)

| Belirti | Kontrol |
|---|---|
| Paket geri yükleme başarısız | .NET 10 SDK, yetkili DevExpress kaynağı ve mevcut lisans. `DX1000` değerlendirme uyarısı akademik demo ortamında ayrıca kayıtlıdır. |
| Live yanıtlıyor, ready 503 | API parolası, hedef izole veritabanı, çalışma rolü ve migration geçmişi. Gizli değerleri paylaşmadan sunucu günlüğündeki hata türüne bakın. |
| TLS doğrulanmıyor | İstemci saatini, sertifika güven zincirini ve URL ile sertifika adının uyumunu kontrol edin. |
| İstemci bağlantısı yok | Hedef API URL'sini, HTTPS portunu, iki sağlık ucunu ve varsa güvenlik duvarını doğrulayın. |
| Demo yeniden hazırlanacak | Hazırlama betiği yeni bir konteyner ve volume ayırır. Önceki volume otomatik silinmez. |
