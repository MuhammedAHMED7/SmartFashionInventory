# Mağaza sahibinin ilk kurulumu

Bu işlem mağazanın tek ana yöneticisini oluşturur. Yönetici kullanıcı adını ve parolayı mağaza sahibi seçer. Kurulum kodu ve kurtarma kodunu yalnızca mağaza sahibi görür.

## 1. Hazırlık

Merkezi API'nin çalıştığını ve istemcinin doğru mağaza sunucusuna bağlı olduğunu doğrulayın. Yerel geliştirme ortamında aşağıdaki iki adresin yanıtı sırasıyla `healthy` ve `setup-required` olmalıdır.

~~~powershell
Invoke-RestMethod 'https://localhost:7147/health/ready'
Invoke-RestMethod 'https://localhost:7147/api/v1/store/status'
~~~

`ready` durumu mevcut bir yöneticiyi gösterir. Kayıtlı yöneticiye ilişkin kurtarma gerekiyorsa yetkili sunucu konsolundaki `auth-admin recover` yolunu kullanın. `recovery-required` durumunda operatörün mevcut yetki kaydını incelemesi gerekir.

## 2. Tek kullanımlık kodu oluşturma

Sunucu bilgisayarında ekran paylaşımı, ekran kaydı ve terminal oturumu kaydı kapalı, özel ve etkileşimli bir PowerShell penceresi açın.

Yerel geliştirme ortamında, proje deposunun kökünden aşağıdaki komutu çalıştırın. API'nin kullandığı mevcut Development ve User Secrets yapılandırması kullanılır. Önceden derlenmiş API çıktısı gerekir.

~~~powershell
dotnet run --project ./SmartFashionInventory.Api --no-build --launch-profile "Phase 02 HTTPS" -- auth-admin issue-setup-code
~~~

Windows Service olarak kurulmuş mağazada, hizmetin korumalı merkezi ayar dizininden kurulu API'nin doğrulanmış sürümüne aynı operatör komutunu verin. [Sunucu hizmeti ve güvenli ayarlar](DESKTOP_DEPLOYMENT.md#merkezi-windows-sunucusunu-bir-kez-hazırlama)

Komut 43 karakterli kodu özel konsolda gösterir. Geçerlilik süresi 15 dakikadır. Yeni kod oluşturmak önceki kodu geçersiz kılar. Kodu komut satırına argüman olarak yazmayın, çıktıyı dosyaya yönlendirmeyin ve mesajlaşma üzerinden paylaşmayın.

## 3. Gerçek yönetici hesabınızı oluşturma

1. **SmartFashionInventory Pro** masaüstü kısayolunu açın. Sunucu hazır olduğunda **İlk Kurulum** seçeneğini kullanın.
2. **Kurulum Doğrulaması** bölümünde özel konsoldaki kodu girin.
3. **Mağaza Bilgileri** bölümünde mağaza adını, isterseniz diğer mağaza bilgilerini ve logoyu girin.
4. **Yönetici Hesabı** bölümünde adınızı, kendi kullanıcı adınızı ve 12–128 karakterlik benzersiz parolanızı girin. Parolayı doğrulayın.
5. **Kurulumu Tamamla** seçeneğine basın. Başarı ekranındaki kurtarma kodunu güvenli bir kişisel kasaya kaydedin. Bu ekran kodu bir kez verir.
6. **Yönetim Girişi** ile kendi hesabınızı kullanın.

Kurulum tamamlandığında Personel Girişi ve Yönetim Girişi kullanılabilir. İlk Kurulum düğmesi görünümden ve klavye gezinmesinden çıkar. Uygulama yeniden açıldığında mağazanın durumu API üzerinden PostgreSQL'den okunur.

## 4. Kurulum sonrası doğrulama

Yetkili operatör mağaza durumunu tekrar okur. Beklenen API durumu `ready` değeridir. PostgreSQL'de tek aktif ana yönetici, ona bağlı tek yetki kaydı, tek mağaza ayarı ve tüketilmiş kurulum kodu kaydı beklenir. Kodun özeti ve son kullanma alanı temizlenmiş olmalıdır.

Yetkili veritabanı oturumunda yalnız aşağıdaki güvenli sayımları kullanın.

~~~sql
BEGIN READ ONLY;
SELECT count(*) AS manager_accounts,
       count(*) FILTER (WHERE "Status" = 1) AS active_managers
FROM sfi_v3."Users" WHERE "RoleId" = 1;

SELECT count(*) AS linked_authority
FROM sfi_v3."StoreAuthority" a
JOIN sfi_v3."Users" u ON a."ManagerUserId" = u."Id"
WHERE u."RoleId" = 1 AND u."Status" = 1;

SELECT count(*) AS store_settings FROM sfi_v3."StoreSettings";

SELECT count(*) AS consumed_grants
FROM sfi_v3."StoreSetupGrant"
WHERE "ConsumedAt" IS NOT NULL AND "CodeHash" IS NULL AND "ExpiresAt" IS NULL;
ROLLBACK;
~~~

Kurulum sonrasında beklenen sayımların her biri 1'dir. Kabul testi kodun yeniden kullanımının ve ikinci kod oluşturmanın reddedildiğini bağımsız test mağazasında doğrular. Gerçek mağaza kabul sonucu, sahibinin kişisel kurulumu tamamlanınca kaydedilir.
