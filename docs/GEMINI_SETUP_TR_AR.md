# Gemini · Kurulum ve تشغيل المساعد

## Türkçe

### Mağaza sahibinin kişisel işlemleri

1. Google hesabınızla [Google AI Studio API anahtarları](https://aistudio.google.com/apikey) sayfasına girin. Projenizi seçin ve yeni Gemini yetkilendirme anahtarı oluşturun. Google'ın güncel anahtar politikası yeni anahtarları hizmet hesabına bağlı yetkilendirme anahtarı olarak oluşturur. [Anahtar güvenliği](https://aistudio.google.com/docs/api-key)
2. Ücretsiz kullanımın proje ve bölgenizde mevcut olduğunu kontrol edin. `gemini-3.5-flash-lite` modelinin Standart ücretsiz katmanı bulunur. Akademik teslim için faturalandırmayı etkinleştirmeyin. Ücretsiz kota yoksa canlı denemeyi durdurun. Ücretsiz katmanda veri kullanım koşullarını inceleyin ve yalnızca sentetik ölçülerle canlı kabul denemesi yapın. [Model ve fiyatlandırma](https://aistudio.google.com/docs/pricing#gemini-3.5-flash-lite)
3. Sunucuda Visual Studio üzerinden **SmartFashionInventory.Api → Manage User Secrets** seçeneğini açın. Mevcut JSON alanlarını koruyarak `Gemini:ApiKey` alanına anahtarınızı ve isteğe bağlı rapor sıralaması için `Gemini:EnableRetailProvider` alanına `true` değerini girin. API'yi güvenli biçimde yeniden başlatın. Anahtarınızı bu sohbet, GitHub, ekran kaydı veya komut geçmişinde paylaşmayın.
4. Anahtar yerel sır deposuna kaydedilince, anahtar değerini vermeden hazır olduğunu bildirmeniz canlı kabul doğrulaması için yeterlidir. Google çağrısı ayrı bir sentetik testte ve ücretsiz kota içinde sınırlı olarak çalıştırılır. Anahtarın hazır ve projenin ücretsiz olduğunu bildirin. Hazırlanan sınırlı test `AcademicGeminiReturnsValidatedSizingChoicesFromActualProvider` yalnız açık ücretsiz proje onayı ve geçerli sunucu anahtarıyla çalışır. Sentetik demo varsayılan olarak sağlayıcıyı kapatır. Ücretsiz proje onayından sonra `./tools/Start-AcademicDemo.ps1 -UseFreeGemini` kullanılır.

### HTTP 403 erişim durumu

Önceki Google hesabında model listesi, model detayları ve token sayımı HTTP 200, gerçek içerik üretimi HTTP 403 döndürdü. Google AI Studio kullanım ekranında 403 Forbidden görüldü. Ayrıntılı denemelerde Google ücretsiz API katmanına uygunluk reddi bildirdi. Varsayılan ve ayrı akademik projede 3.5 Flash-Lite ile 3.1 Flash-Lite reddedildi. Faturalandırma kapalıyken ücretsiz API'ye uygun bir proje gereklidir. Sunucu bu durumu `ai_free_tier_unavailable` olarak ayrı bildirir. Uygun bir proje anahtarıyla seçici testi bir kez çalıştırın. [Google hata giderme](https://aistudio.google.com/docs/troubleshooting). Anahtarın kendisini veya sağlayıcı yanıt gövdelerini paylaşmayın.

**Güncel akademik kabul:** Öğrencinin diğer Google hesabındaki uygun ücretsiz projede uygulamaya özel sunucu anahtarı oluşturuldu. Gemini 3.5 Flash-Lite ile gerçek beden sıralaması, yetkilendirilmiş HTTPS/PostgreSQL isteği, DevExpress Beden Rehberi ve perakende öneri seçimi canlı olarak başarılı. [Test raporu](ACADEMIC_FINALIZATION_REPORT.md) · [Gerçek WinForms kanıtı](screenshots/academic/real-gemini-size-guide.png). Anahtar yerel sunucu User Secrets deposunda saklanır.

### Sunucu yapılandırması ve davranış

1. **Yapay Zekâ Asistanı** yerel PostgreSQL raporlarını anahtarsız çalıştırır. Gemini ile öneri sıralamasını açmak için yetkili sunucuda bir **Gemini Developer API** projesi ve anahtarı kullanın. Akademik kullanımda ücretli kotayı etkinleştirmeyin. Ücretsiz katmanın veri kullanım koşullarını inceleyin. [Anahtar rehberi](https://aistudio.google.com/docs/api-key) · [Kota, ücret ve veri koşulları](https://aistudio.google.com/docs/pricing)
2. Visual Studio'da **SmartFashionInventory.Api → Manage User Secrets** alanına `Gemini:ApiKey` değerini özel olarak girin. Rapor önerilerinin sıralanması için `Gemini:EnableRetailProvider` değerini yetkili ortamda `true` yapın. Sunucu dağıtımında bu ayarları korumalı sır deposundan, örneğin `Gemini__ApiKey` ve `Gemini__EnableRetailProvider` ile sağlayın. User Secrets bir şifreleme kasası değildir. Bağlantı ayarlarını koruyun ve anahtarı Git, ekran görüntüsü, sohbet, istemci dosyası veya komut geçmişine koymayın.
3. `Gemini:Model` varsayılanı `gemini-3.5-flash-lite`. Sunucuyu yeniden başlatın. Yetkili bir test çalışanıyla sentetik veride bir rapor sorun ve **Gemini kullan** seçeneğini kullanın. Kaynak ve toplamlar PostgreSQL'den gelir. Konsol veya ekran paylaşımında anahtar göstermeyin. Canlı çağrı sonucu ayrı kaydedilir. [Model](https://aistudio.google.com/docs/models/gemini-3.5-flash-lite) · [Yapılandırılmış çıktı](https://aistudio.google.com/docs/structured-output)

4.17.12 ile serbest soru yanıtı da aynı sunucu ayarını kullanır. Gemini açıkken mevcut serbest soru ve bir önceki sohbet sorusu, görev kodu ve izinli konu kodları Google'a gönderilebilir. Kişisel bilgi veya sır yazmayın. Filtre her özel ifadeyi tanıyamaz. Sadece yerel raporlar için **Gemini kullan** seçimini kaldırın. Satış ve stok sorgularını API yetki kontrolünden sonra hesaplar. Rapor tabloları Gemini'ye gönderilmez.

## العربية

عند تفعيل Gemini قد يُرسل السؤال الحرّ والسؤال السابق من المحادثة ورمز الدور والموضوعات المسموحة إلى Google. تجنّب كتابة معلومات شخصية أو سرية. ألغِ تحديد **Gemini kullan** لاستخدام التقارير المحلية. لا تُرسل جداول المتجر ضمن المحادثة.

1. التقارير المحلية تعمل دون مفتاح. يحفظ المشغّل مفتاح **Gemini Developer API** على المضيف فقط في `Gemini:ApiKey` عبر **Manage User Secrets** للتطوير أو مخزن أسرار النشر. تفعيل الفوترة أو تجاوز الحصة المجانية يحتاج موافقة المالك وشروط استخدام مقبولة. [المفاتيح](https://aistudio.google.com/docs/api-key) · [التسعير وشروط البيانات](https://aistudio.google.com/docs/pricing)
2. تشغيل ترتيب اقتراحات التقارير اختياري. يضبط المشغّل `Gemini:EnableRetailProvider=true`، ويختار الموظف **Gemini kullan** عند الاستعلام. إعادة تشغيل API تطبق إعداد المضيف. إذا لم يُهيأ المفتاح أو تعذّر المزود، تظهر نتيجة محلية مؤيدة بالبيانات. يظل دليل المقاسات خاضعاً لموافقة الإرسال الخاصة به.
3. اختبار الاتصال الحي يحتاج تفويضاً وإعداد حصة معتمدين. استخدم حساباً وبيانات اصطناعية، وطلباً واحداً، وسجّل نتيجته مستقلة عن محاكاة HTTP. يظهر رمز **Yapay Zekâ Asistanı** في قائمة الدور بعد تحديث العميل والخادم.

## Boyut tabloları · جداول قياسات المنتجات

يمكن للمشغّل إضافة نطاقات جسم موثقة لكل SKU على الخادم في `Gemini:SizeCharts:<SKU>`. يدعم كل سجل `Height` و`Chest` و`Waist` و`Hip` بالسنتيمتر. يقابل كل نطاق `Min` و`Max`. استخدم جدولاً موثقاً لنفس المتغير، ويدخل العميل القياسات اللازمة لتطابق النطاقات المتاحة. عند المطابقة يتخذ الخادم قراره محلياً بين الأصناف المتاحة ويعرض مصدر القياس. عند غياب المطابقة يستشير Gemini بعد الموافقة بنطاقات مقربة ورموز مؤقتة. تبقى التوصية تقديرية. لا تُحفظ قياسات الزبون. [تقرير المرحلة](PHASE_16_REPORT.md)
