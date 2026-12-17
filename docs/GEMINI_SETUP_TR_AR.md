# Gemini · Kurulum ve تشغيل المساعد

## Türkçe

1. **Yapay Zekâ Asistanı** yerel PostgreSQL raporlarını anahtarsız çalıştırır. Gemini ile öneri sıralamasını açmak için yetkili sunucuda bir **Gemini Developer API** projesi ve anahtarı kullanın. Ücretli kotayı yalnız mağaza sahibi onaylarsa açın. Ücretsiz katmanın veri kullanım koşullarını inceleyin. [Anahtar rehberi](https://aistudio.google.com/docs/api-key) · [Kota, ücret ve veri koşulları](https://aistudio.google.com/docs/pricing)
2. Visual Studio'da **SmartFashionInventory.Api → Manage User Secrets** alanına `Gemini:ApiKey` değerini özel olarak girin. Rapor önerilerinin sıralanması için `Gemini:EnableRetailProvider` değerini yetkili ortamda `true` yapın. Sunucu dağıtımında bu ayarları korumalı sır deposundan, örneğin `Gemini__ApiKey` ve `Gemini__EnableRetailProvider` ile sağlayın. User Secrets bir şifreleme kasası değildir. Bağlantı ayarlarını koruyun ve anahtarı Git, ekran görüntüsü, sohbet, istemci dosyası veya komut geçmişine koymayın.
3. `Gemini:Model` varsayılanı `gemini-3.5-flash-lite`. Sunucuyu yeniden başlatın. Yetkili bir test çalışanıyla sentetik veride bir rapor sorun ve **Gemini ile önerileri sırala** seçeneğini kullanın. Kaynak ve toplamlar PostgreSQL'den gelir. Konsol veya ekran paylaşımında anahtar göstermeyin. Canlı çağrı sonucu ayrı kaydedilir. [Model](https://aistudio.google.com/docs/models/gemini-3.5-flash-lite) · [Yapılandırılmış çıktı](https://aistudio.google.com/docs/structured-output)

## العربية

1. التقارير المحلية تعمل دون مفتاح. يحفظ المشغّل مفتاح **Gemini Developer API** على المضيف فقط في `Gemini:ApiKey` عبر **Manage User Secrets** للتطوير أو مخزن أسرار النشر. تفعيل الفوترة أو تجاوز الحصة المجانية يحتاج موافقة المالك وشروط استخدام مقبولة. [المفاتيح](https://aistudio.google.com/docs/api-key) · [التسعير وشروط البيانات](https://aistudio.google.com/docs/pricing)
2. تشغيل ترتيب اقتراحات التقارير اختياري. يضبط المشغّل `Gemini:EnableRetailProvider=true`، ويختار الموظف **Gemini ile önerileri sırala** عند الاستعلام. إعادة تشغيل API تطبق إعداد المضيف. إذا لم يُهيأ المفتاح أو تعذّر المزود، تظهر نتيجة محلية مؤيدة بالبيانات. يظل دليل المقاسات خاضعاً لموافقة الإرسال الخاصة به.
3. اختبار الاتصال الحي يحتاج تفويضاً وإعداد حصة معتمدين. استخدم حساباً وبيانات اصطناعية، وطلباً واحداً، وسجّل نتيجته مستقلة عن محاكاة HTTP. يظهر رمز **Yapay Zekâ Asistanı** في قائمة الدور بعد تحديث العميل والخادم.

## Boyut tabloları · جداول قياسات المنتجات

يمكن للمشغّل إضافة نطاقات جسم موثقة لكل SKU على الخادم في `Gemini:SizeCharts:<SKU>`. يدعم كل سجل `Height` و`Chest` و`Waist` و`Hip` بالسنتيمتر. يقابل كل نطاق `Min` و`Max`. استخدم جدولاً موثقاً لنفس المتغير، ويدخل العميل القياسات اللازمة لتطابق النطاقات المتاحة. عند المطابقة يتخذ الخادم قراره محلياً بين الأصناف المتاحة ويعرض مصدر القياس. عند غياب المطابقة يستشير Gemini بعد الموافقة بنطاقات مقربة ورموز مؤقتة. تبقى التوصية تقديرية. لا تُحفظ قياسات الزبون. [تقرير المرحلة](PHASE_16_REPORT.md)
