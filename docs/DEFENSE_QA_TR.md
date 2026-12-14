# Savunma soruları ve cevapları

| Soru | Kısa yanıt |
|---|---|
| Neden C#? | Ders gereksinimine uyuyor. Tip güvenliği sayesinde domain durumlarını ve DTO sözleşmelerini derleme aşamasında kontrol ediyorum. WinForms ve ASP.NET Core aynı dilde. |
| Neden DevExpress? | Windows Designer ile çalışabilen formlar, grid, çizelge, görsel tema ve dışa aktarma bileşenleri sağlıyor. Dağıtım yetkisi lisansa bağlı. |
| Neden PostgreSQL? | Ayrı Windows istemcilerinden eşzamanlı işlemler merkezi bir veritabanına gider. FK, CHECK, transaction ve benzersizlik kuralları tutarlılığı korur. |
| ASP.NET Core Web API ne yapıyor? | Oturumları, yetki ve konum kontrollerini, iş komutlarını ve merkezi veritabanı erişimini yönetiyor. WinForms HTTPS üzerinden DTO gönderiyor. |
| Veritabanı neden istemciden ayrı? | Çalışan bilgisayarı yalnız API adresini bilir. Veritabanı kimlik bilgileri sunucudadır ve kullanıcı yetkisi her komutta kontrol edilir. |
| OOP nerede? | `InventoryStock` rezervasyonu kendi metodu içinde denetler. `Product`, `Entity` tabanını kullanır. `IGeminiClient` sağlayıcı uygulamasını tüketen servisten ayırır. |
| Authentication ve Authorization farkı? | Authentication oturumun kime ait olduğunu belirler. Authorization bu kişinin istenen eylemi ilgili konumda yapıp yapamayacağına karar verir. |
| RBAC nedir? | Rollere taban izinler vermek. Uygulama ek izinleri ve kullanıcının konumunu da değerlendirir. |
| SignalR nedir? | API'nin yetkili istemciye yeni olay sinyali göndermesini sağlayan .NET gerçek zamanlı taşıma katmanı. |
| Transactional Outbox ne işe yarar? | İş değişikliğiyle olay kaydı birlikte yazılır. Arka plan dağıtıcısı, commit edilmiş olaydan bildirim üretir. |
| Transaction nedir? | Aynı işleme bağlı değişiklikler birlikte kesinleşir veya geri alınır. Satışta fiş, bakiye ve hareket aynı iş sınırındadır. |
| Idempotency-Key ne işe yarar? | Yeniden gönderimde aynı komutun ikinci kez yan etki üretmesini engeller. Farklı içerikle aynı anahtar kullanımı reddedilir. |
| Son parça iki kez satılır mı? | Kasa işlemi bakiyeyi yetkili transaction ve eşzamanlılık kontrolüyle değiştirir. Son birim için diğer onay başarısız olur. |
| Parolalar nasıl tutuluyor? | Düz metin kaydedilmez. Sürümlü, tuzlanmış PBKDF2 ve sabit zamanlı karşılaştırma kullanılır. Oturumlar askıya alma gibi değişikliklerde iptal edilebilir. |
| Gemini nasıl çalışıyor? | API önce yetkili ve satılabilir SKU adaylarını seçer. Gemini'nin yapılandırılmış önerisi doğrulanır. Sağlayıcı arızasında arayüz durum bildirir. |
| API anahtarı nasıl korunuyor? | Yalnız sunucu secret yapılandırmasında kalır. WinForms'a, depoya veya teslim arşivine eklenmez. |
| İnternet kesilirse ne olur? | Yerel ağ ve sunucu erişilebilirken çekirdek işlemler devam edebilir. Gemini dış erişime ihtiyaç duyar. API'ye bağlantı kaybında ekran durum bildirir. Açık işlemin sonucu bağlantı dönünce sorgulanır. |
| Yedek nasıl alınır? | PostgreSQL mantıksal yedeği şifreli saklanır, ayrı veritabanına geri yüklenir. İzinler, satırlar, kısıtlar ve stok kıyaslanır. |
| Hangi sorunlarla karşılaştın? | Paket/lisans uyarısı, HTTPS başlangıç profili, kesinti sonrası hazır olma ve WinForms görünüm sorunları aşama raporlarında kanıtlandı. DX1000 için dağıtım incelemesi sürüyor. |
| Nasıl test ettin? | Phase 11 xUnit sonucu 30/0/0. Gerçek HTTPS, ayrı PostgreSQL, WinForms ve yedek geri dönüşü yerelde kullanıldı. İkinci fiziksel cihaz ve canlı Gemini ayrı işler olarak kaydedildi. |
