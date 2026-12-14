# Gemini yerel kurulum · إعداد Gemini محلياً

## Türkçe

1. Yetkili Google AI Studio hesabınızla bir Gemini API anahtarı oluşturun. Kurumunuz izin veriyorsa kapsamını Gemini API ile sınırlandırın. Ücretli kota veya faturalandırmayı etkinleştirmeden önce ayrıca karar verin. [Google API anahtarı rehberi](https://aistudio.google.com/docs/api-key)
2. Visual Studio'da **SmartFashionInventory.Api → Manage User Secrets** açın. `Gemini:ApiKey` alanına anahtarı doğrudan kendi yerel pencerenizde girin. Model için varsayılanı koruyun veya sunucuda `Gemini:Model` ayarlayın. Mevcut PostgreSQL ayarlarını koruyarak JSON düzenleyin. Yetkili dağıtımda aynı anahtarı sunucunun gizli değer deposundan `Gemini__ApiKey` olarak bağlayın. User Secrets geliştirmede Git dışındadır ve disk şifreleme aracı değildir.
3. API'yi yeniden başlatın. Satıcı hesabıyla **Satışlar → Yapay Zekâ Beden Rehberi** ekranını açın. Sentetik beden profili ve yapay ürün bilgisi ile tek istekte öneri alın. Sonuç yapısal olarak okunmalı. Dönen SKU seçili konumdaki stok adaylarından olmalı ve satılabilir miktarı pozitif olmalı. Başarılı bir canlı istek gözlemlenene dek durum **NOT RUN** kalır.
4. Anahtarı istemciye, projeye, komut geçmişine, Git'e, ekran görüntüsüne veya sohbet mesajına eklemeyin. Demo hazırlama betiği canlı Gemini çağrıları yapmaz. [Uygulama ve HTTP simülasyonu](PHASE_10_REPORT.md)

## العربية

1. أنشئ مفتاح Gemini من حساب مخوّل في Google AI Studio. قيّد استعماله بخدمة Gemini عند توفر هذا الخيار. يحتاج تفعيل الفوترة إلى قرار منفصل. [دليل مفاتيح Google](https://aistudio.google.com/docs/api-key)
2. افتح **Manage User Secrets** لمشروع **SmartFashionInventory.Api** وأدخل القيمة محلياً في الحقل `Gemini:ApiKey` مع الحفاظ على إعدادات PostgreSQL الحالية. يمكن ضبط الطراز عبر `Gemini:Model`. في النشر يُحقن المفتاح في الخادم عبر مخزن أسرار بإعداد `Gemini__ApiKey`. يحفظ User Secrets القيم خارج Git في التطوير، ويلزم تأمين الجهاز والتخزين.
3. أعد تشغيل API واستعمل حساب بائع في بيانات معزولة. افتح **Satışlar → Yapay Zekâ Beden Rehberi** ونفّذ طلباً واحداً ببيانات مقاس اصطناعية. تحقق من بنية الرد، ومن أن SKU المقترح مسموح في موقع البائع وله كمية متاحة. تظل النتيجة **NOT RUN** إلى أن يُنفّذ الاختبار فعلياً.
4. احتفظ بالمفتاح على الخادم. تجنّب وضعه في المحادثة أو Git أو لقطات الشاشة أو إعدادات تطبيق الموظف أو سجل أوامر الطرفية.
