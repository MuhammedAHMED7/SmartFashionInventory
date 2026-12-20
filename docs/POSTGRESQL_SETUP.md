# إعداد PostgreSQL وVisual Studio — Phase 02 إلى Phase 04

تُستخدم PostgreSQL مستقلة بأسماء صغيرة تبدأ بـ `sfi_v3_`. في هذه المرحلة اختُبرت صورة `postgres:16` المحلية على loopback، ونسخت قاعدة التطوير واستعيدت إلى قاعدة منفصلة. اتصال Neon القديمة وترقية سجلاتها يحتاجان موافقة مستقلة. [نتائج المصالحة](DB_CONVERSION_REPORT.md)

## البيئة المحلية التي جرى إصلاحها

في البيئة الحالية، أُنشئت قاعدة `sfi_v3_dev_local` وطبقت عليها الترحيلات والبيانات الاصطناعية. حاوية `sfi-v3-dev` تستخدم الوحدة الدائمة `sfi-v3-dev-data` وتستمع على `127.0.0.1:15432`. قاعدة `sfi_v3_test_local` مستقلة وفارغة للتشغيل المستقبلي. شُغّل التحقق الآلي على قاعدة اختبار مؤقتة أخرى وحُذفت قاعدة الاختبار المؤقتة بعد اكتماله.

إذا كان Docker أو الحاوية متوقفاً عند جلسة لاحقة، شغّل الحاوية الحالية من Docker Desktop. أُعدّت قاعدة التطوير واتصال API لهذا الجهاز بالفعل. اختر **Phase 02 HTTPS** واضغط F5. احتفظ بوحدة التخزين عند إعادة تشغيل الحاوية.

## إنشاء قاعدة اصطناعية محلية

استخدم PostgreSQL مثبتة مسبقاً على جهازك أو Docker Desktop محلياً. إن لم تتوفر الأداة، ثبّت الخيار الذي تختاره من موزعه الرسمي. إذا لم توجد صورة `postgres:16` لدى Docker، نزّلها بإجراء صريح `docker pull postgres:16`. المثال التالي لـ PowerShell 7 ويحتاج منفذاً محلياً متاحاً. اختر اسم حاوية ومنفذاً مميزين لأهدافك، واحفظ كلمة المرور في مخزن محلي لتتمكن من إعادة الاتصال. [PostgreSQL على Windows](https://www.postgresql.org/download/windows/)

~~~powershell
$env:POSTGRES_PASSWORD = Read-Host 'Choose the dedicated local PostgreSQL password' -MaskInput
docker run --pull never --detach --name sfi-v3-dev --publish 127.0.0.1:15432:5432 --env POSTGRES_PASSWORD postgres:16
Remove-Item Env:POSTGRES_PASSWORD
docker exec sfi-v3-dev pg_isready -h 127.0.0.1 -U postgres -d postgres
docker exec sfi-v3-dev createdb -U postgres sfi_v3_dev_local
docker exec sfi-v3-dev createdb -U postgres sfi_v3_test_local
~~~

انتظر أن يعيد `pg_isready` حالة قبول الاتصالات قبل إنشاء القاعدتين. في PostgreSQL محلية مثبتة أنشئ القاعدتين نفسيهما بواسطة `createdb` أو pgAdmin، واستخدم عنوان loopback والمنفذ الفعلي. يصل عميل WinForms إلى الخادم عبر API فقط. تُعرض خطوات الترخيص والإعداد في [README](../README.md).

## إعداد مخطط التطوير والاختبار

- من جذر الحل، اضبط بيئة `Development` ومتغير `SFI_V3_ADMIN_CONNECTION` بإدخال محلي مقنّع. استخدم `Host=127.0.0.1`، والمنفذ المخصص وقاعدة `sfi_v3_dev_local` وهوية تشغيل الترحيل الخاصة بالمضيف. يمكن استخدام `SSL Mode=Disable` لتجربة PostgreSQL الاصطناعية على loopback. يتطلب الاتصال البعيد `SSL Mode=VerifyFull`. [أمان Npgsql](https://www.npgsql.org/doc/security.html)
- يرفض الأمر الإداري الأهداف البعيدة، وقواعد الإنتاج، وقاعدة غير قابلة للاتصال. يشغّل `db seed` بيانات العرض فقط ويعيد النتيجة دون مضاعفة في مرات التشغيل اللاحقة.

~~~powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:SFI_V3_ADMIN_CONNECTION = Read-Host 'Paste the dedicated local development connection string' -MaskInput
dotnet run --project SmartFashionInventory.Api --no-launch-profile -- db migrate
dotnet run --project SmartFashionInventory.Api --no-launch-profile -- db seed
Remove-Item Env:SFI_V3_ADMIN_CONNECTION
~~~

اختبار التكامل يحتاج قاعدة `sfi_v3_test_*` فارغة وقابلة للتخلص منها. ينشئ الترحيل بيانات الاختبار ويحفظها في تلك القاعدة، لذلك اختر قاعدة اختبار فارغة جديدة لكل تشغيل لهذا السيناريو. للتحقق المحلي على نفس الجهاز:

~~~powershell
$env:SFI_V3_TEST_CONNECTION = Read-Host 'Paste the empty local test database connection string' -MaskInput
dotnet test SmartFashionInventory.Tests/SmartFashionInventory.Tests.csproj
Remove-Item Env:SFI_V3_TEST_CONNECTION
~~~

في التشغيل العادي يقرأ API المفتاح `ConnectionStrings:InventoryV3` من تكوين ASP.NET Core، ويمكن تمثيله بالمتغير `ConnectionStrings__InventoryV3`. في VS استخدم **Manage User Secrets** لمشروع API في Development. أضف مفتاح الاتصال بقيمة قاعدة التطوير عبر المحرّر المحلي. في حالة جلسة F5 التي لم ترَ المخزن الاعتيادي، استُخدم مخزن User Secrets مخصص لهذا المشروع خارج Git ومقيّد بحساب Windows الحالي. يشير إليه المفتاح `Development:UserSecretsFile` في `SmartFashionInventory.Api/appsettings.Local.json` المتجاهَل، ويحمل الملف مساراً فقط. يُقرأ هذا المرجع في Development عند غياب الإعداد المعتاد، وتظل إعدادات البيئة وسطر الأوامر الصريحة ذات أولوية. خصّص هوية تشغيل لها `CONNECT` إلى القاعدة و`USAGE` على `sfi_v3` و`SELECT` على `Products` و`__EFMigrationsHistory` لفحص الصحة. أضف منح الهوية المحددة أدناه في Phase 03. اضبط الاعتماد عبر قناة محلية محمية، واحفظ دور الترحيل والنسخ بأذونات مستقلة. [إدارة أسرار ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-10.0)

## التشغيل في Visual Studio 2026

1. أغلق أي نسخة قديمة من التطبيق ثم افتح الحل. شغّل `dotnet dev-certs https --trust` على جهاز التطوير، وراجع نافذة ثقة Windows. يضبط ملف `Phase 02 HTTPS` بيئة Development، ويضمن إعداد `Kestrel:Endpoints:Https:Url` الاستماع محلياً على `https://localhost:7147`. اختر ملف الحل المشترك **Phase 03 - HTTPS and WinForms** واضغط F5 لتشغيل الخادم والعميل معاً. لبدء API وحده، اختر مشروع API والملف **Phase 02 HTTPS**. إذا ظل إصدار قديم يعمل، أغلق عملية API القديمة الخاصة بالمشروع قبل F5.
2. افتح `https://localhost:7147/health/live` و`/health/ready`. ينتظر `ready` قاعدة مهاجرة ويمكن للخدمة تشغيل `live` أثناء عدم توافر القاعدة. في Development يتوفر `/openapi/v1.json`.
3. شغّل مشروع WinForms. الإعداد الافتراضي هو `https://localhost:7147`. لتغييره انسخ نموذج العميل إلى `%LOCALAPPDATA%/SmartFashionInventory/client.settings.local.json` وعدّل `ApiBaseUrl`، أو حدّد `SFI_API_BASE_URL` في بيئة عملية العميل. يظهر **Sunucu Bağlantısı** وإجراء **Bağlantıyı Kontrol Et**. عند تشغيل API والقاعدة تظهر **Sunucu bağlantısı hazır.**.

## الاختبار من جهاز Windows آخر

1. في شبكة خاصة مخوّلة، جهّز اسماً ثابتاً مثل `inventory.test.example` يطابق شهادة الخادم التي يثق بها الجهازان. أضف إعداد endpoint محلياً باسم `Kestrel:Endpoints:Https:Url` بالقيمة `https://<server-LAN-IP>:7147`، وحدّد مسار شهادة الخادم وكلمة مرورها في إعدادات Kestrel المحمية. اربط Kestrel بواجهة LAN المحددة، وافتح TCP 7147 من شبكة الاختبار فقط. لا تفتح منفذ PostgreSQL لأجهزة الموظفين. [إعداد نقاط HTTPS في Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel/endpoints?view=aspnetcore-10.0)
2. في الجهاز الثاني، تأكّد من حل اسم DNS ومن الثقة بسلسلة الشهادة، ثم افتح `https://inventory.test.example:7147/health/ready` وتحقق من 200. اضبط `ApiBaseUrl` بالقيمة نفسها دون مسار، وشغّل نسختي WinForms على الجهازين واضغط **Bağlantıyı Kontrol Et** على كل منهما. دوّن النتيجة على الجهازين.
3. أوقف API وأعد الفحص. يظهر تعذر الاتصال بالتركية. أعد تشغيل الخادم وتحقق من عودة الاتصال. استخدم شهادة موقعة وموثوقة للـ LAN. شهادة `localhost` التطويرية تخص الاختبار المحلي على المضيف.

## النسخ والاستعادة والترحيلات التاريخية

خذ نسخة `pg_dump --format=custom` من بيئة التطوير عبر حساب مخول، واحفظها خارج Git. أنشئ قاعدة استعادة فارغة ثم طبّق `pg_restore --exit-on-error --dbname` مع اسم هدف الاستعادة، وقارن عدد الصفوف والأرصدة والحركات والقيود. احتفظ بالنسخ بصلاحيات ضيقة وسياسة احتفاظ. اختبر الاستعادة قبل أي تبديل. [النسخ والاستعادة PostgreSQL](https://www.postgresql.org/docs/current/backup.html)

أُنشئ ترحيل V3 وسجل EF مستقل في `sfi_v3`. تبقى الترحيلات الثلاثة التاريخية وملفات Designer وSnapshot محفوظة. يمكنك توليد SQL للمراجعة دون اتصال باستخدام `dotnet ef migrations script --idempotent --project SmartFashionInventory.Api --context InventoryDbContext`. لأي هدف مخصص بعيد مثل مشروع Neon مستقل بعد موافقتك، تطبّق الإدارة SQL المراجع بهوية منفصلة مع الاتصال المباشر وTLS المتحقق. يبقى فحص محتوى Neon القديمة أو استيراده خارج هذه المرحلة. [طرق تطبيق ترحيلات EF Core](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying) · [تقرير الترحيل](DB_CONVERSION_REPORT.md)

## صلاحيات تشغيل Phase 03

نفّذ المنح بواسطة مسؤول PostgreSQL على قاعدة V3 المستهدفة بعد تطبيق ترحيل الهوية وأخذ نسخة استعادة. تفصل هوية التشغيل عن مالك قاعدة البيانات ودور الترحيل، وتقتصر على الاتصال بقاعدة التطبيق. صيغت الأسماء لقواعد التطوير المحلية. في الخادم المشترك تضبط الإدارة منع الوصول إلى قواعد أخرى بسياسة اتصال خاصة بالدور أو عزل قاعدة التطبيق، وتراجع أثر أي تعديل لصلاحيات PUBLIC قبل تنفيذه.

~~~sql
GRANT SELECT ON
  sfi_v3."Roles", sfi_v3."Users", sfi_v3."Permissions", sfi_v3."RolePermissions",
  sfi_v3."UserPermissions", sfi_v3."UserLocationAssignments", sfi_v3."EmployeeRequests",
  sfi_v3."EmployeeRequestReviews", sfi_v3."StoreAuthority", sfi_v3."InventoryLocations",
  sfi_v3."StaffSessions", sfi_v3."StaffSessionRefreshes", sfi_v3."AuthorityTransfers",
  sfi_v3."AuditLogs", sfi_v3."Products", sfi_v3."__EFMigrationsHistory" TO sfi_v3_runtime;
GRANT INSERT ON
  sfi_v3."Users", sfi_v3."UserPermissions", sfi_v3."UserLocationAssignments",
  sfi_v3."EmployeeRequests", sfi_v3."EmployeeRequestReviews", sfi_v3."StoreAuthority",
  sfi_v3."StaffSessions", sfi_v3."StaffSessionRefreshes", sfi_v3."AuthorityTransfers",
  sfi_v3."AuditLogs" TO sfi_v3_runtime;
GRANT UPDATE ON
  sfi_v3."Users", sfi_v3."UserPermissions", sfi_v3."EmployeeRequests",
  sfi_v3."EmployeeRequestReviews", sfi_v3."StoreAuthority", sfi_v3."StaffSessions",
  sfi_v3."StaffSessionRefreshes", sfi_v3."AuthorityTransfers" TO sfi_v3_runtime;
GRANT DELETE ON sfi_v3."UserLocationAssignments" TO sfi_v3_runtime;
GRANT USAGE ON SEQUENCE sfi_v3."Users_Id_seq", sfi_v3."UserPermissions_Id_seq",
  sfi_v3."EmployeeRequests_Id_seq", sfi_v3."AuditLogs_Id_seq" TO sfi_v3_runtime;
~~~

تظل صلاحيات تعديل المخزون وDDL وتغيير سجلات التدقيق خارج دور التشغيل. افحص الاتصال بالهوية التشغيلية الحالية من `/health/ready` و`/api/v1/auth/registration-options` بعد تشغيل API.

## ترحيل وصلاحيات Phase 04

يتطلب مخطط Phase 04 الترحيل `20261213171151_CatalogInventoryV3`. عند ترقية قاعدة موجودة، أنشئ نسخة قبل الترحيل، واستعدها في قاعدة منفصلة، وجرّب الترحيل هناك، وقارن الأعداد وبصمات الحقول الأصلية. اتبع إجراء `db migrate` أعلاه بهوية الترحيل الصريحة. يُفصل اعتماد الخدمة على User Secrets عن هوية المالك أو الترحيل. أضف منح Phase 04 التالية بعد منح Phase 03 للمخطط `sfi_v3` بصفة مالك المخطط.

~~~sql
BEGIN;
GRANT SELECT ON sfi_v3."Categories", sfi_v3."CatalogValues", sfi_v3."ProductImages", sfi_v3."InventoryStocks", sfi_v3."StockMovements", sfi_v3."InventoryAdjustments" TO sfi_v3_runtime;
GRANT INSERT ON sfi_v3."Products", sfi_v3."Categories", sfi_v3."CatalogValues", sfi_v3."ProductImages", sfi_v3."InventoryStocks", sfi_v3."InventoryAdjustments" TO sfi_v3_runtime;
GRANT INSERT ("ProductId","LocationId","Reference","Kind","Before","After","Delta","ActorUserId","OccurredAt","Reason","Document","OriginalMovementId") ON sfi_v3."StockMovements" TO sfi_v3_runtime;
GRANT UPDATE ("Name","NameKey","IsActive") ON sfi_v3."Categories", sfi_v3."CatalogValues" TO sfi_v3_runtime;
GRANT UPDATE ("Sku","Name","NameKey","Barcode","StyleCode","CategoryId","Brand","Size","Color","BrandOptionId","SizeOptionId","ColorOptionId","ProductType","Description","SalePriceKurus","IsActive","UpdatedAt") ON sfi_v3."Products" TO sfi_v3_runtime;
GRANT UPDATE ("Png") ON sfi_v3."ProductImages" TO sfi_v3_runtime;
GRANT UPDATE ("PurchasePriceKurus") ON sfi_v3."Products" TO sfi_v3_runtime;
GRANT DELETE ON sfi_v3."Products", sfi_v3."ProductImages" TO sfi_v3_runtime;
GRANT UPDATE ("OnHand","LowStockThreshold") ON sfi_v3."InventoryStocks" TO sfi_v3_runtime;
GRANT UPDATE ("Status","DecidedBy","DecidedAt","DecisionKey","DecisionReason","MovementId","ResultOnHand") ON sfi_v3."InventoryAdjustments" TO sfi_v3_runtime;
GRANT USAGE ON SEQUENCE sfi_v3."Products_Id_seq", sfi_v3."Categories_Id_seq", sfi_v3."CatalogValues_Id_seq", sfi_v3."StockMovements_Id_seq", sfi_v3."InventoryAdjustments_Id_seq" TO sfi_v3_runtime;
COMMIT;
~~~

صلاحيات التشغيل تستبعد تعديل العمود `Reserved` وتعديل أو حذف `StockMovements` وإنشاء كائنات المخطط. افحص `/health/ready` عند تشغيل API، وتحقق من الكتالوج باستخدام حساب اصطناعي على قاعدة اختبار عند اختبار منحة الكتابة. قاعدة التطوير بقيت دون مدير دائم. [أدلة الترقية والاستعادة](PHASE_04_REPORT.md)

## ترحيل وصلاحيات Phase 05

يرقّي `20261214010842_InternalTransfersV3` المخطط بأمر `db migrate` بهوية الترحيل. احفظ نسخة مشفرة، اختبر استعادتها على قاعدة خاصة، ثم جرّب الترقية وتحقق من بصمات بيانات المرحلة السابقة. تُضاف المنح الآتية إلى منح Phase 03 وPhase 04، ويمتد حق التعديل إلى عمود المحجوز لتوثيق الحجز في المعاملة. تستمر حماية دفتر المخزون من التعديل والحذف. [دليل الاستعادة في Phase 05](PHASE_05_REPORT.md)

~~~sql
BEGIN;
GRANT SELECT ON sfi_v3."StockRequests", sfi_v3."StockRequestLines", sfi_v3."StockTransfers",
    sfi_v3."StockTransferLines", sfi_v3."StockRequestEvents" TO sfi_v3_runtime;
GRANT INSERT ON sfi_v3."StockRequests", sfi_v3."StockRequestLines", sfi_v3."StockTransfers",
    sfi_v3."StockTransferLines", sfi_v3."StockRequestEvents" TO sfi_v3_runtime;
GRANT UPDATE ("Status","UpdatedAt") ON sfi_v3."StockRequests" TO sfi_v3_runtime;
GRANT UPDATE ("Approved","Shipped","Received","Cancelled","Returned","WrittenOff") ON sfi_v3."StockRequestLines" TO sfi_v3_runtime;
GRANT UPDATE ("Received","Settled","Reported") ON sfi_v3."StockTransferLines" TO sfi_v3_runtime;
GRANT UPDATE ("Result") ON sfi_v3."StockRequestEvents" TO sfi_v3_runtime;
GRANT UPDATE ("Reserved") ON sfi_v3."InventoryStocks" TO sfi_v3_runtime;
GRANT USAGE ON SEQUENCE sfi_v3."StockRequests_Id_seq", sfi_v3."StockRequestLines_Id_seq", sfi_v3."StockTransfers_Id_seq",
    sfi_v3."StockTransferLines_Id_seq", sfi_v3."StockRequestEvents_Id_seq" TO sfi_v3_runtime;
COMMIT;
~~~

## ترحيل وصلاحيات Phase 06

يُطبق `20261214014023_PurchasingSuppliersV3` بهوية الترحيل بعد أخذ نسخة مشفرة والتحقق من استعادتها على قاعدة مستقلة. أضف منح التشغيل الآتية إلى منح المراحل السابقة. يحصر محفّز قاعدة البيانات حذف بنود أوامر الشراء في المسودات، وتغطي قيود الحركات سلامة دفعات الاستلام. [دليل الاستعادة](PHASE_06_REPORT.md)

~~~sql
BEGIN;
GRANT SELECT, INSERT ON sfi_v3."Suppliers", sfi_v3."PurchaseOrders", sfi_v3."PurchaseOrderLines",
    sfi_v3."PurchaseReceipts", sfi_v3."PurchaseReceiptLines", sfi_v3."PurchaseEvents" TO sfi_v3_runtime;
GRANT UPDATE ("Code","Company","CompanyKey","Contact","Phone","Email","Address","TaxNumber","TaxOffice","Note","IsActive","UpdatedAt")
    ON sfi_v3."Suppliers" TO sfi_v3_runtime;
GRANT UPDATE ("SupplierId","WarehouseId","OrderDate","ExpectedDate","Note","Status","ApprovedBy","UpdatedAt")
    ON sfi_v3."PurchaseOrders" TO sfi_v3_runtime;
GRANT UPDATE ("Requested","Approved","Received","Cancelled","UnitCostKurus") ON sfi_v3."PurchaseOrderLines" TO sfi_v3_runtime;
GRANT UPDATE ("Result") ON sfi_v3."PurchaseEvents" TO sfi_v3_runtime;
GRANT DELETE ON sfi_v3."PurchaseOrderLines" TO sfi_v3_runtime;
GRANT USAGE ON SEQUENCE sfi_v3."Suppliers_Id_seq", sfi_v3."PurchaseOrders_Id_seq", sfi_v3."PurchaseOrderLines_Id_seq",
    sfi_v3."PurchaseReceipts_Id_seq", sfi_v3."PurchaseReceiptLines_Id_seq", sfi_v3."PurchaseEvents_Id_seq" TO sfi_v3_runtime;
COMMIT;
~~~

## ترحيل وصلاحيات Phase 07

يُطبّق `20261214033434_SalesCashierReturnsV3` بهوية الترحيل بعد اختبار النسخة المشفّرة واستعادتها إلى قاعدة مستقلة. أضف المنح التالية إلى منح التشغيل السابقة. لا تُمنح صلاحيات تحديث أو حذف البيع والإيصال وبنودهما أو حذف المرتجعات. حُصر حذف بنود الطلب في مسار تعديل المسودة أو طلب المراجعة قبل تأكيده في API. [نتائج Phase 07](PHASE_07_REPORT.md)

~~~sql
BEGIN;
GRANT SELECT, INSERT ON sfi_v3."SaleOrders",sfi_v3."SaleOrderLines",sfi_v3."RegisterSales",sfi_v3."RegisterSaleLines",
    sfi_v3."SaleSlips",sfi_v3."SaleRefunds",sfi_v3."SaleRefundLines",sfi_v3."SalesEvents" TO sfi_v3_runtime;
GRANT UPDATE ("Status","UpdatedAt") ON sfi_v3."SaleOrders" TO sfi_v3_runtime;
GRANT UPDATE ("Quantity","QuotedKurus","QuotedOnHand","QuotedReserved") ON sfi_v3."SaleOrderLines" TO sfi_v3_runtime;
GRANT UPDATE ("Status","UpdatedAt","Number","DecidedBy") ON sfi_v3."SaleRefunds" TO sfi_v3_runtime;
GRANT UPDATE ("MovementId") ON sfi_v3."SaleRefundLines" TO sfi_v3_runtime;
GRANT UPDATE ("Result") ON sfi_v3."SalesEvents" TO sfi_v3_runtime;
GRANT DELETE ON sfi_v3."SaleOrderLines" TO sfi_v3_runtime;
GRANT USAGE ON SEQUENCE sfi_v3."SaleOrders_Id_seq",sfi_v3."SaleOrderLines_Id_seq",sfi_v3."RegisterSales_Id_seq",
    sfi_v3."RegisterSaleLines_Id_seq",sfi_v3."SaleRefunds_Id_seq",sfi_v3."SaleRefundLines_Id_seq",sfi_v3."SalesEvents_Id_seq" TO sfi_v3_runtime;
COMMIT;
~~~

## ترحيل وصلاحيات Phase 08

استعد النسخة المشفّرة في قاعدة مستقلة قبل تشغيل `db migrate` بهوية الترحيل لتطبيق `20261214091959_NotificationsReportsV3`. يحتاج العامل إلى المنح التالية بالإضافة إلى المنح السابقة. ينشئ محفّزا التدقيق والرصيد الأحداث بصلاحية محددة لمالك المخطط، فيما يحدّث دور التشغيل حالة المعالجة والقراءة فقط.

~~~sql
BEGIN;
GRANT SELECT ON sfi_v3."NoticeOutbox", sfi_v3."Notifications", sfi_v3."NotificationRecipients" TO sfi_v3_runtime;
GRANT INSERT ON sfi_v3."Notifications", sfi_v3."NotificationRecipients" TO sfi_v3_runtime;
GRANT UPDATE ("NextAttemptAt","Attempts","ErrorCode","MaterializedAt","CompletedAt") ON sfi_v3."NoticeOutbox" TO sfi_v3_runtime;
GRANT UPDATE ("ReadAt") ON sfi_v3."NotificationRecipients" TO sfi_v3_runtime;
GRANT USAGE ON SEQUENCE sfi_v3."Notifications_Id_seq" TO sfi_v3_runtime;

-- Apply after StoreSetupAndAdministrationV4.
GRANT SELECT, INSERT ON sfi_v3."StoreSetupGrant", sfi_v3."StoreSettings" TO sfi_v3_runtime;
GRANT UPDATE ("CodeHash","ExpiresAt","ConsumedAt") ON sfi_v3."StoreSetupGrant" TO sfi_v3_runtime;
GRANT UPDATE ("Name","Phone","Email","Address","Logo","Version") ON sfi_v3."StoreSettings" TO sfi_v3_runtime;
GRANT EXECUTE ON FUNCTION sfi_v3.repair_pending_staff_notices(integer) TO sfi_v3_runtime;
COMMIT;
~~~

يمكن ضبط `Notifications:WorkerEnabled=false` لإيقاف المطالبة بالأحداث عند صيانة العامل. يظل إدراج Outbox جزءاً من معاملة الأعمال، وتُستعاد الأحداث عند تفعيله مجدداً. [تقرير المرحلة](PHASE_08_REPORT.md)
