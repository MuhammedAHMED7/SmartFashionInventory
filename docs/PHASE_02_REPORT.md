# Phase 02 — PostgreSQL & Central API Foundation

**التاريخ** 2026-12-13 بتوقيت تركيا

**الحالة** اعتمد الطالب Phase 02 ضمن نطاق الاختبارات المحلية في 2026-12-13. اختبار جهازَي Windows مستقلين `NOT RUN` ومؤجل إلى Phase 11. ترخيص DevExpress للتوزيع ما زال قيد المتابعة.

**الأساس** `main / 99a26dd`. اعتمد الطالب MVP V3 والبنية المركزية وأذن بهذه المرحلة وحدها. Phase 00 وPhase 01 معتمدتان.

## ما تغير

| الموضع | العمل |
|---|---|
| `SmartFashionInventory.slnx` | خمسة مشاريع. WinForms الحالي، ASP.NET Core API، Core، Contracts، واختبارات. |
| `SmartFashionInventory.Api` | مضيف .NET 10 مع DI، وإعداد اتصال PostgreSQL من جهة الخادم، وHTTPS، وسياسة صلاحية افتراضية مقيدة، وOpenAPI للتطوير، وفحصي الصحة ومعالجة أخطاء عامة بسجل منقح. يحمل Infrastructure سياق EF والترحيل وseed الإداري. |
| `SmartFashionInventory.Core` و`SmartFashionInventory.Contracts` | كيانات الهوية والمخزون ونموذج seed وDTO الصحة. Core مستقل عن EF وWinForms. يعيد `InventoryStock` استخدام قاعدة الرصيد المتاح عبر خصائص مغلفة، وتعرض Entity الوراثة المشتركة. تستخدم الخدمات واجهات واضحة وCollections وGenerics في EF والمجموعات. |
| مشروع `SmartFashionInventory` | مدخل **Sunucu Bağlantısı** عبر HttpClient وDevExpress مع عناوين قابلة للضبط ورسائل تركية. يستهلك MainForm واجهات خدمات بدلاً من DbContext، ويظل غير متاح خلال التأسيس. احتُفظ بالنماذج والموارد ومصدر PostgreSQL القديم خارج التجميع الفعلي، وبقيت ملفات ترحيلاته التاريخية مطابقة. |
| `SmartFashionInventory.Tests` | اختبارات قواعد النموذج وTLS وعقد الصحة وعميل Windows والقيود والتزامن مع PostgreSQL. |
| التوثيق و`.gitignore` | قواعد الإعداد المحلي، [المخطط المنفّذ](DB_SCHEMA.md)، [تقرير الترحيل](DB_CONVERSION_REPORT.md)، وسجل التقدم وتعليمات VS وLAN. ما زال UI/UX Pro Max موجوداً محلياً، وCrimson Noir محفوظة لمرحلتها. |

المصادقة الفعلية وحساب المدير التشغيلي ومسارات قراءة بيانات الموظفين أو تعديلها مؤجلة. طلبات المبيعات والتزويد والمشتريات وإشعارات SignalR وGemini والتصميم تظل في مراحلها. لا يحمل ملف إعداد العميل أسرار قاعدة أو Gemini.

## الاختبارات الفعلية

Windows مع SDK ‏10.0.401، .NET 10.0.12، DevExpress ‏26.1.7، EF Core ‏10.0.16، Npgsql provider وdriver ‏10.0.4، وASP.NET Core OpenAPI ‏10.0.12. استخدم الاختبار Docker المثبّت مسبقاً وصورته المحلية `postgres:16` التي شغلت PostgreSQL ‏16.15، بنشر حصري على loopback.

| الاختبار | الحالة | الدليل |
|---|---|---|
| Clean Restore | **PASS** | `dotnet restore SmartFashionInventory.slnx --force --no-http-cache` بمسار مخرجات وNuGet config مؤقتين، وقراءة حزم DevExpress المستخرجة عبر `RestoreFallbackFolders`. مجلد DevExpress المستخرج لا يحوي جميع ملفات `.nupkg` لاستخدامه كمصدر مستقل. |
| Build للحل بالكامل | **PASS** | خمسة مشاريع، صفر أخطاء في البناء المعزول الأول وتحذير `DX1000`، وصفر أخطاء في إعادة البناء. في المسار العادي كانت نافذة سابقة تقفل بعض DLL؛ بقيت مفتوحة وعُزلت المخرجات. عند الاختبار في Visual Studio أغلق نافذة النسخة القديمة أولاً. |
| الخادم وHTTPS وعقود API | **PASS** | شغّل xUnit Kestrel فعلياً. `live` يعيد 200، و`ready` يعيد 503 قبل الترحيل و200 بعده. HTTP الصريح يعاد بـ400. OpenAPI يتضمن الصحة في Development ويعيد 404 في Production؛ لا يخرج مسار مخزون. بعد إصلاح fallback أعيد تشغيل الحزمة. |
| PostgreSQL وMigrations | **PASS** | `db migrate` مرتين على التطوير، وEF Migrate مرتين على قاعدة الاختبار. اختبار تطابق Snapshot وتوليد SQL تراكمي قابل لإعادة التطبيق دون اتصال نجحا. أداة Scaffold المحلية `dotnet-ef 10.0.13` أعطت تحذير فرق التصحيح مع runtime ‏10.0.16. |
| PK / FK / التفرد / الكميات والتزامن | **PASS** | رفض مفتاح رصيد مكرر وموقع غير موجود وSKU وحركة مكررين ورصيد سالب وحجز أكبر من الرصيد. محاولة مديرين متزامنة أنشأت واحداً، ونجح حسابان للدور العادي نفسه. رُفض طلب تسجيل لدور المدير، ورفض EF تعديل نسخة رصيد قديمة عبر `xmin`. |
| البيانات التجريبية | **PASS** | 36 SKU و72 رصيداً و72 حركة افتتاح، سبعة أدوار وصفر موظفين في seed. تكرار الأمر ومحاولتان متزامنتان لم تضاعفا البيانات. حسابات القيود كانت اصطناعية في قاعدة الاختبار المنفصلة. |
| أكثر من عميل على الجهاز نفسه | **PASS** | عميلان HTTP مستقلان ومتزامنان اتصلا بالمضيف المحلي نفسه عبر HTTPS. |
| تعطل الخادم وعميل WinForms | **PASS** | فحص `DesktopApiClient` الحقيقي رجع `Unreachable` بعد إيقاف Kestrel، ورفض الشهادة غير الموثوقة، واستجاب لحالة 503. فحص مخرجات WinForms في Debug وRelease أكد غياب EF Core وNpgsql وملفات الإعداد المحلي. أُنتجت مخرجات النشر محلياً للفحص دون توزيع. |
| النسخ والاستعادة | **PASS** | `pg_dump` و`pg_restore` في قاعدة مختلفة مع إجمالي 936 وحدة وتطابق أعداد الأرصدة والحركات والقيود. [دليل المصالحة](DB_CONVERSION_REPORT.md) |
| F5 وفحص WinForms المرئي | **PASS** | شُغّل ملف Phase 02 HTTPS من Visual Studio. ظهرت رسالة تعذر الاتصال بعد إيقاف API، ثم `Sunucu bağlantısı hazır.` في النافذة نفسها بعد إعادة تشغيل API وإعادة الفحص. |
| اتصال جهازَي Windows مستقلين | **NOT RUN** | أُجّل إلى Phase 11 (`V3-T27`) لعدم توفر جهاز Windows ثانٍ. |
| Neon القديمة والمصادقة والنشر النهائي | **NOT RUN** | لا اتصال بالمصدر التاريخي ولم تُستورد أي بيانات. مصادقة Phase 03 وWindows Service للإصدار النهائي في مراحلها. |

أعاد الأمر `dotnet test SmartFashionInventory.Tests/SmartFashionInventory.Tests.csproj --no-build --no-restore` مع مسار المخرجات المعزول وPostgreSQL الاختبارية **11 ناجحاً، 0 فشل، 0 تخطٍ**. احتُفظ بالسجلات الفعلية في هذا التقرير دون معلومات الترخيص أو أسرار الاتصال.

## Restore عند استخدام DevExpress Offline Packages

يتعامل Restore مع حزم DevExpress المثبّتة والمستخرجة كمجلد fallback. استخدم المسار الفعلي لتثبيت DevExpress لديك إذا تعذر Restore من الإعدادات المعتادة:

~~~powershell
dotnet restore SmartFashionInventory.slnx --source https://api.nuget.org/v3/index.json '-p:RestoreFallbackFolders=C:/Program Files/DevExpress 26.1/Components/Offline Packages' --force --no-http-cache
~~~

## Doğrulama adımları

1. Visual Studio 2026'da eski uygulama penceresini kapatın ve `SmartFashionInventory.slnx` çözümünü derleyin. `SmartFashionInventory.Api` için **Phase 02 HTTPS** profilini seçin. Geliştirme veritabanı ve sertifika adımları [PostgreSQL kurulumunda](POSTGRESQL_SETUP.md) yer alır.
2. `https://localhost:7147/health/live` için **200 / healthy**, migration uygulanmış veritabanıyla `/health/ready` için **200 / healthy** beklenir. Ayar yoksa veya veritabanı kapalıysa hazır durum **503 / unavailable** olur.
3. `SmartFashionInventory` istemcisini ikinci başlangıç projesi olarak açın. **Sunucu Bağlantısı** penceresinde **Sunucu bağlantısı hazır.** beklenir. API'yi durdurun, **Bağlantıyı Kontrol Et** düğmesine basın ve **Sunucuya ulaşılamıyor. Bağlantıyı ve sunucu adresini kontrol edin.** metnini doğrulayın.
4. Phase 11'de sunucuyu LAN sertifikası ve DNS adıyla yeniden çalıştırın. İkinci Windows cihazında aynı API adresini ayarlayın. İki cihazda **Bağlantıyı Kontrol Et** ile HTTPS erişimini doğrulayın. Sertifikaya güvenilmediğinde istemci **Sunucu sertifikası doğrulanamadı.** uyarısını göstermelidir.

التراجع يكون بإيقاف النسخة التجريبية واستعمال مخرجات الإصدار السابق عند الحاجة، مع إبقاء قاعدة V3 ونسخها المعزولة. تراجع مخطط التطوير يعتمد على نسخة مجربة منفصلة. لا تطبق ترحيلاً عكسياً على قاعدة مشتركة ضمن هذا الإجراء. رسالة commit المقترحة بعد الاعتماد `feat: establish PostgreSQL and central API foundation`.

## متابعة الاختبار المحلي عبر Visual Studio

**سبب توقف PostgreSQL**. أظهر فحص الحاوية المتوقفة أن `POSTGRES_PASSWORD` و`POSTGRES_PASSWORD_FILE` غائبان، وهو ما يفسر رسالة التهيئة وحالة `Exited (1)`. إصدار PowerShell المتاح للفحص يدعم `-MaskInput`. لا يثبت الفحص ما حدث أثناء إدخال كلمة المرور في الجلسة الأصلية.

**استعادة البيئة المحلية**. أثبت فحص للقراءة فقط أن `sfi-v3-dev-data` فارغة، مع غياب `PG_VERSION` و`pg_control`. استُخدمت الوحدة نفسها. جرت التهيئة في حاوية مساعدة مؤقتة دون شبكة مع إدخال كلمة المرور عبر ملف ذاكرة مؤقت، ثم استُبدلت الحاوية الموقوفة وحدها. الحاوية النهائية تحتفظ بالوحدة الدائمة وتعرض PostgreSQL 16.15 محلياً على `127.0.0.1:15432`. لا توضع كلمة مرور التهيئة في بيانات تعريف الحاوية النهائية.

**الأدوار والتخزين المحلي**. أنشئت كلمات مرور عشوائية بطول 256 بت وحُفظت عبر DPAPI لحساب Windows الحالي. طُبّق الترحيل والـ seed على `sfi_v3_dev_local` بدور إداري محدود بهذا الغرض. تُركت `sfi_v3_test_local` فارغة، واستخدمت الاختبارات قاعدة مؤقتة منفصلة. يستخدم API دوره المستقل `sfi_v3_runtime` للتحقق من الجاهزية. أثبت الاختبار استخدام SCRAM ووجود صلاحية القراءة على جدولي الفحص وغياب صلاحيات الكتابة وإنشاء الكائنات والاتصال بقاعدة الاختبار.

**إصلاح F5**. يحدد Kestrel الآن نقطة HTTPS على 7147 صراحة، ويضبط ملف التشغيل Development. في جلسة F5 كان مصدر المفتاح الوحيد `appsettings.json` بقيمته الفارغة. أثبت فحص عملية التصحيح أن المسار الاعتيادي لـ User Secrets يطابق المسار المجرّب من سطر الأوامر، لكن العملية أعادت `DirectoryNotFoundException` عند فتحه. لم تُفترض علة لنظام Windows وراء اختلاف الرؤية. حُفظ مفتاح `ConnectionStrings:InventoryV3` عبر User Secrets في مخزن محلي مخصص خارج المستودع، ومقيّد بحساب Windows الحالي. يقرأ Development مرجع المسار المتجاهَل عند غياب إعداد المفتاح المعتاد، مع إبقاء الإعداد الصريح من البيئة أو سطر الأوامر ذا الأولوية. استجابة الصحة العامة تعرض حالتها فقط. سجل التشخيص يعرض اسم المصدر أو رمز PostgreSQL دون قيمة الاتصال.

| إعادة التحقق | النتيجة الفعلية |
|---|---|
| Visual Studio F5، ملف Phase 02 HTTPS | **PASS**. استمع API على 7147 بدون تمرير `--urls`. أعاد `/health/live` و`/health/ready` كليهما `200 {"status":"healthy"}` باستخدام فحص الشهادة الاعتيادي. |
| DevExpress WinForms، Sunucu Bağlantısı | **PASS**. ظهرت `Sunucuya ulaşılamıyor. Bağlantıyı ve sunucu adresini kontrol edin.` بعد إيقاف API من Visual Studio. بعد إعادة التشغيل وإعادة فحص الاتصال ظهرت `Sunucu bağlantısı hazır.` في النافذة نفسها. |
| التنمية والمصالحة | **PASS**. 36 SKU و72 رصيداً و72 حركة افتتاح و936 وحدة، بلا اختلاف بين الأرصدة والحركات. 4 مواقع و7 أدوار وصفر حسابات موظفين في التطوير، و16 جدولاً شاملاً سجل EF، و52 قيداً. إعادة seed لم تضف سجلات. |
| Restore وBuild وxUnit النهائي | **PASS**. صفر أخطاء بناء، و11 اختباراً ناجحاً من 11. خلصت إعادة الاختبار من قاعدة التحقق المؤقتة وأبقت قاعدة الاختبار الدائمة مستقلة. |
| جهازان Windows مستقلان | **NOT RUN**. اتصال العميل وAPI وPostgreSQL جرى على جهاز Windows واحد. مؤجل إلى Phase 11. |

بقيت الحاوية وAPI وواجهة WinForms قيد التشغيل عند إنهاء التحقق. ظل ترخيص DevExpress للتوزيع في المتابعة وفق التقرير السابق. لم تشمل المتابعة قاعدة Neon القديمة أو أي حاوية غير الحاوية المستهدفة. اعتمد الطالب المرحلة ضمن النطاق المحلي بعد اختباره اليدوي.

## اعتماد الطالب — 2026-12-13

راجع الطالب التقرير ونفذ الاختبارات المحلية يدوياً. سجل النتائج التالية قبل اعتماد المرحلة.

| اختبار الطالب | النتيجة |
|---|---|
| تشغيل Web API | **PASS** |
| HTTPS على المنفذ 7147 | **PASS** |
| `/health/live` | **PASS** |
| `/health/ready` | **PASS** |
| PostgreSQL المحلية | **PASS** |
| اتصال WinForms بالخادم | **PASS** |
| اكتشاف انقطاع الخادم | **PASS** |
| عودة الاتصال بعد تشغيل الخادم | **PASS** |
| الاتصال من جهازَي Windows مستقلين | **NOT RUN** — مؤجل إلى Phase 11 (`V3-T27`). |

**القرار**. Phase 02 معتمدة ضمن نطاق الاختبارات المحلية. يظل التحقق من ترخيص DevExpress للتوزيع وتحذير `DX1000` ضمن المتابعة. Phase 03 تنتظر موافقة صريحة على البدء.
