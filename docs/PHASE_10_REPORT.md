# Phase 10 — Gemini AI Integration

اكتمل دليل المقاسات **Yapay Zekâ Beden Rehberi** للبائع واجتاز التحقق المحلي بمحاكاة HTTP. اتصال Google Gemini الحقيقي **NOT RUN** لغياب مفتاح في إعداد الخادم. يظل القبول النهائي لهذا الاتصال مفتوحاً.

## الوظائف والبنية

- يختار البائع موقع البيع والتصنيف ونوع المنتج، ويدخل الطول والوزن وقياسات اختيارية وتفضيل المقاس والقَصّة. تبقى موافقة الإرسال بجانب زر **Beden Önerisi Al**. تعرض النافذة التركية التوصية التقريبية والمتغير وSKU واللون والسعر والمخزون والبدائل، وتوضح محدودية الدقة عند غياب جدول قياسات المنتج أو الماركة. تستخدم النافذة عناصر Crimson Noir وDevExpress، بما فيها السمتان وحالات الانتظار والإلغاء والفراغ والتعذر. استُخدم UI/UX Pro Max لمراجعة الحقول والموافقة وتغذية الحالة.
- تتحقق API المركزية من الجلسة ودور `Satıcı` وصلاحيات البيع والكتالوج والمخزون وتقاطُعها في الموقع، وتبني قائمة حية حتى 24 متغيراً من PostgreSQL. يفصل التنفيذ سجل القدرات والتحقق والاستعلام وترتيب المزود وعرض WinForms. قدرة دليل المقاسات وحدها متاحة.
- يرسل الخادم إلى Google نطاقات تقريبية وعلامات مقاس قياسية ومعرّفات مؤقتة للمتغيرات والألوان. تبقى SKU والأسماء والأسعار والكميات والقياسات الدقيقة داخل النظام، ولا تُحفظ قياسات الزبون أو طلبات الدليل في قاعدة البيانات. يتحقق الخادم من JSON ومطابقة البدائل ثم يعيد فحص الجلسة والموقع والسعر والمخزون. تظهر أسباب تركية محددة من النظام.
- يستخدم **Sepete Ekle** مسار البحث في سلة Phase 07 ويعيد التحقق من السعر والتوافر. يحتفظ المستخدم بالقرار على المسودة؛ تأكيد البيع وخصم المخزون يعملان عبر المسار التشغيلي الحالي. تظل وظائف البيع الأساسية متاحة عند تعذّر Gemini.
- اختير `gemini-3.5-flash-lite` لاستقراره ودعمه للمخرجات المنظمة وسرعة هذا المسار. يستخدم الخادم REST عبر HTTPS مع `responseJsonSchema`، وحدود للطلب والرد، ومهلة افتراضية 12 ثانية، وخمسة طلبات للبائع وثلاثين للعملية الخادمة في الدقيقة، وثلاثة طلبات متزامنة دون طابور. يبقى النموذج قابلاً للتعديل في `Gemini:Model`. [النموذج](https://aistudio.google.com/docs/models/gemini-3.5-flash-lite) · [واجهة REST](https://aistudio.google.com/api-reference/generate-content/generate-content)

## مفتاح الخادم والتشغيل

في Visual Studio افتح **Manage User Secrets** من مشروع `SmartFashionInventory.Api` وضع المفتاح محلياً في `Gemini:ApiKey`. في النشر استخدم آلية أسرار الخادم لإمداده بقيمة `Gemini__ApiKey`. يرسل الخادم المفتاح في ترويسة `x-goog-api-key` إلى مضيف Google المحدد، مع منع إعادة التوجيه وتعطيل تسجيل طلبات عميل المزود. قد يترتب على الاستخدام الفعلي استهلاك حصة أو تكلفة بحسب إعداد الحساب وشروط معالجة البيانات. [دليل المفتاح](https://aistudio.google.com/docs/api-key) · [شروط Google](https://aistudio.google.com/docs/terms)

يمكن إعادة تشغيل إصدار Phase 09 بالقاعدة الحالية لأن المرحلة لم تضف ترحيلاً أو تخزيناً جديداً. عند غياب المفتاح يظل دليل المقاسات في حالة إعداد غير مكتمل مع رسالة تركية.

## التحقق الفعلي

| الفحص | النتيجة | الدليل |
|---|---|---|
| بناء `SmartFashionInventory.slnx` | **PASS** | `dotnet build SmartFashionInventory.slnx --no-restore`، SDK 10.0.405 وبيئة الاختبار .NET 10.0.16 على Windows. صفر أخطاء؛ تحذير `DX1000` رُصد أثناء تجميع WinForms. |
| `Phase=10` · `V3-T25` وجزء سجل القدرات من `V3-T26` | **2 PASS** | اختبار للمفتاح والحدود، واختبار PostgreSQL معزولة وKestrel عبر HTTPS وWinForms فعلي. غُطيت المدخلات والموافقة والصلاحيات والخصوصية، والرد الصحيح والخاطئ، والمهلة والإلغاء وانقطاع الاتصال والحصة وتغيّر التوافر. اختُبرت إعادة تسعير السلة ورفض المنتج النافد، وبقاء مسار البيع صالحاً دون المزود. |
| الانحدار المتأثر مباشرة | **3 PASS** | قراءة جسم HTTP بعد الترويسات، وصحة Kestrel وOpenAPI، وإدخال باركود في محرر WinForms مع توليد مستند إيصال. أُعيد اختبار الباركود منفرداً بعد مهلة في الجولة المجمّعة. |
| Google Gemini الحقيقي · `V3-T26` | **NOT RUN** | غاب مفتاح المزود عن إعداد الخادم المحلي. اللقطات والتوصيات من المحاكاة. |
| Designer الموسّع وDPI المتعددة وجهازا Windows والانحدار الشامل | **NOT RUN** | ضمن أعمال المتابعة المنفصلة في Phase 11. |
| ترخيص إعادة توزيع DevExpress | **NOT RUN** | `DX1000` قائم، وتُتابَع حقوق التوزيع في Phase 11. |

حُصرت الاختبارات بالأوامر `dotnet test SmartFashionInventory.Tests/SmartFashionInventory.Tests.csproj --no-build --no-restore --filter "Phase=10|FullyQualifiedName~StaffClientBoundsTheResponseBodyReadAfterHeaders|FullyQualifiedName~KestrelServesHealthAndDevelopmentOpenApiWithoutExposingInventory"` وفلتر مستقل `FullyQualifiedName~KeyboardBarcodeAndReceiptDocumentWorkOnRealWinForms`. الحصيلة النهائية عبر الجولات الانتقائية **5 PASS / 0 FAIL / 0 SKIP**. صُحّحت ترجمة استعلام تصنيفات EF Core إلى SQL وأُعيد اختبار المسار بنجاح.

تطابقت بصمات سجلات قاعدة التطوير قبل الاختبارات وبعدها، بما فيها المخزون والتزويد والمشتريات والمبيعات والإشعارات والتدقيق. بقيت القاعدة عند 36 SKU و72 رصيداً و72 حركة افتتاحية و936 قطعة و4 مواقع و7 أدوار. استُخدم حساب مدير اصطناعي في قاعدة الاختبار المعزولة.

## الملفات والأدلة

- `SmartFashionInventory.Api/Assistant/` و`ApiHost.cs` و`appsettings.json` لخدمات الدليل والربط الآمن بالمزود. `SmartFashionInventory.Contracts/SizeGuideContracts.cs` لعقود العميل والخادم.
- `SmartFashionInventory/SalesUi/` و`Services/StaffApiClient.cs` و`Presentation/CrimsonIcons.cs` و`Program.cs` لواجهة الدليل وتسليم الاختيار إلى السلة. رمز الدليل SVG أصلي؛ اللقطات من بيانات اصطناعية وعناصر التطبيق.
- `SmartFashionInventory.Tests/SizeGuideTests.cs` و`ApiTests.cs` للتغطية الانتقائية، ووثائق الخطة وAPI والأمان والاختبارات والتقدم لمراجعة النطاق.

[نموذج فاتح](screenshots/phase10/form-light.png) · [توصية فاتحة](screenshots/phase10/recommendation-light.png) · [تعذّر الاتصال](screenshots/phase10/offline-light.png) · [نموذج داكن](screenshots/phase10/form-dark.png) · [توصية داكنة](screenshots/phase10/recommendation-dark.png)

حُفظت [متابعة التحسينات البصرية](PHASES.md#متابعة-التصميم-والتحقق-في-phase-11) ضمن خطة Phase 11، ويحتاج بدء تلك المرحلة إلى تفويض مستقل.
