# مخطط PostgreSQL المنفّذ — Phase 02 إلى Phase 08

تستخدم خدمة API المخطط `sfi_v3` وسجل EF Core الخاص به. أنشأ ترحيل `20261212231621_FoundationV3` خمسة عشر جدول أعمال، إضافة إلى سجل الترحيلات. وسّع ترحيل `20261213115758_StaffAuthenticationV3` جداول الهوية وأضاف أربعة جداول. يحدد [النموذج العام](DATABASE.md) نطاق الوحدات اللاحقة.

## MVP V4 güncel şema

Phase 17 doğrulamasında `sfi_v3` şeması sekiz migration ve 47 tablo içerir. Son migration `20261217103851_StoreSetupAndAdministrationV4`, `StoreSetupGrant` ve `StoreSettings` singleton tablolarını ekler. İkisi de `Id = 1` kısıtıyla korunur. Kurulum kodu hash ve süre ile sınırlıdır. Tüketim sonrası hash ve süre temizlenir. `StoreSettings` merkezi ad, logo ve sürümü saklar. Bu iki kayıt arasındaki bağlantı hizmetin kurulum kuralıyla sağlanır. [Güncel anahtar eki](diagrams/phase12/POSTGRESQL_KEYS.md).

## العلاقات المنفّذة

~~~mermaid
erDiagram
    ROLES |o--o{ USERS : assigned
    ROLES ||--o{ ROLE_PERMISSIONS : grants
    PERMISSIONS ||--o{ ROLE_PERMISSIONS : included
    USERS ||--o{ USER_PERMISSIONS : recipient
    USERS ||--o{ USER_PERMISSIONS : grantor
    PERMISSIONS ||--o{ USER_PERMISSIONS : delegated
    INVENTORY_LOCATIONS |o--o{ USER_PERMISSIONS : scoped
    USERS ||--o{ USER_LOCATION_ASSIGNMENTS : assigned
    INVENTORY_LOCATIONS ||--o{ USER_LOCATION_ASSIGNMENTS : located_at
    USERS ||--o{ EMPLOYEE_REQUESTS : applicant
    USERS |o--o{ EMPLOYEE_REQUESTS : decider
    ROLES ||--o{ EMPLOYEE_REQUESTS : desired_role
    USERS ||--o| STORE_AUTHORITY : primary_manager
    INVENTORY_LOCATIONS |o--o{ EMPLOYEE_REQUESTS : requested_at
    EMPLOYEE_REQUESTS ||--o{ EMPLOYEE_REQUEST_REVIEWS : receives
    USERS ||--o{ EMPLOYEE_REQUEST_REVIEWS : reviews
    USERS ||--o{ STAFF_SESSIONS : signs_in
    STAFF_SESSIONS ||--o{ STAFF_SESSION_REFRESHES : rotates
    USERS ||--o{ AUTHORITY_TRANSFERS : initiates
    USERS ||--o{ AUTHORITY_TRANSFERS : accepts
    DEPARTMENTS |o--o{ INVENTORY_LOCATIONS : contains
    CATEGORIES ||--o{ PRODUCTS : classifies
    PRODUCTS ||--o{ INVENTORY_STOCKS : stocked
    INVENTORY_LOCATIONS ||--o{ INVENTORY_STOCKS : balance
    INVENTORY_STOCKS ||--o{ STOCK_MOVEMENTS : records
    USERS |o--o{ STOCK_MOVEMENTS : actor
    USERS |o--o{ AUDIT_LOGS : actor
    INVENTORY_LOCATIONS |o--o{ AUDIT_LOGS : at
~~~

| الوحدة | القيود الفعلية |
|---|---|
| الهوية | تحفظ `Users` الحالة والدور وتجزئة الاعتماد والنسخة الأمنية، وتفرد اسم الدخول المعياري. الفهرس الجزئي `UX_Users_OnePrimaryManager` يمنع حساباً ثانياً بدور المدير. بقية الأدوار تقبل حسابات مستقلة متعددة. قيد `StoreAuthority` يسمح بصف واحد. يفحص مشغّل PostgreSQL المؤجل عند الالتزام تطابق الصف مع المدير النشط، ويسمح بالحالة الخالية قبل التهيئة فقط. يبقى نقل المرجع وتغيير الدور في معاملة واحدة. |
| الطلبات والتفويض | `EmployeeRequests` يحفظ الدور المطلوب منفصلاً وطلباً مفتوحاً واحداً للحساب، ويستبعد دور المدير. `UserPermissions` يقيّد المنح بالمانح والمستفيد والإذن والموقع والمدة، ويمنع المنح الذاتي والمنح المفتوح المكرر. يحفظ `EmployeeRequestReviews` توصية مستقلة لكل طلب ومراجع. يمكنك طلب موقع عند التسجيل. يحدد المدير المواقع المعتمدة والدور وتاريخ القرار. يراجع الخادم نطاق التفويض وانتهاءه وإلغاءه عند كل استخدام. |
| الجلسات والاسترداد | ترتبط `StaffSessions` بالمستخدم ونسخته الأمنية. تحمل `StaffSessionRefreshes` بصمات التجديد وحالة الاستهلاك. تحمل `AuthorityTransfers` بصمة رمز النقل ومصدره ومستلمه وصلاحيته. تحفظ `StoreAuthority` بصمة آخر رمز استرداد صالح. |
| الكتالوج | `Products` يمثل SKU لقطعة بلون ومقاس محددين. يفرض PostgreSQL صيغة SKU المعيارية وتفردها وأسعار TRY بالكروش غير السالبة. ترتبط المنتجات بـ `Categories`، والأقسام بـ `InventoryLocations` على حدة. |
| الأرصدة والحركة | مفتاح `InventoryStocks` مركب من المنتج والموقع. يفرض PostgreSQL `0 ≤ Reserved ≤ OnHand`. نظام `xmin` يتيح رفض حفظ تعديل مبني على نسخة قديمة. تحمل الحركة FK إلى الرصيد، ومرجعاً فريداً، وكمية قبل/بعد متسقة. سجل التدقيق يحفظ مرجع العمل والفاعل والموقع عند وجودهما. |

## الوحدات التالية

- **Phase 06** تضيف الموردين وأوامر الشراء وبنودها ووثائق الاستلام الجزئي.
- **Phase 07** تضيف طلبات البيع وبنودها والمبيعات والدفعات التشغيلية والإيصالات والمرتجعات. نطاق V3 للدفعات هو تسجيل العملية داخل المتجر. تبقى خدمات الدفع الإلكتروني الخارجية خارج هذه المرحلة. يرتبط كل بيع بطلب فريد، ويُلحق الإيصال والخصم ومرجع الإعادة بالحفظ نفسه.
- **Phase 08** تكمل outbox والإشعارات والمستلمين وحالة القراءة وربط SignalR.

تستخدم أوامر المراحل التالية معاملات قصيرة، وتحقق الكمية بتحديث مشروط، وتقفل المستندات والصفوف بترتيب ثابت عند الحاجة، وتحفظ الأثر والتدقيق ونتيجة الإعادة معاً. أثبتت Phase 02 قيد الحركة الفريدة ورفض التعديل المتزامن المتأخر. أثبتت Phase 03 بقاء جرد التطوير دون تغيير، وقيود المدير والتوصيات والتفويضات على قاعدة اختبار مستقلة. [تصميم API](API_DESIGN.md) · [دليل الترحيل والاختبار](DB_CONVERSION_REPORT.md)

## إضافات Phase 04

الترحيل `20261213171151_CatalogInventoryV3` يوسّع الجداول الموجودة. يحتوي `Products` على سجل لكل متغير ويجمع `StyleCode` المتغيرات. SKU فريد، والباركود غير الفارغ فريد. تركيبة النموذج والمقاس واللون فريدة، ويُخزن سعر البيع في `SalePriceKurus` من نوع `bigint`. يحفظ السجل حالة المتغير وتواريخ الإنشاء والتعديل. يستمر استخدام `Categories` للتصنيف بمعزل عن موقع التخزين.

| العلاقة | القيود |
|---|---|
| `Categories` ← `Products` | فئة واحدة لكل متغير، ومفتاح مرجعي فريد للاسم المطبّع |
| `CatalogValues` ← `Products` | مراجع النوع Brand أو Size أو Color، وتفرد الاسم المطبّع لكل نوع |
| `Products` ← `ProductImages` | صفر أو صورة واحدة لكل متغير، بايتات PNG داخل PostgreSQL |
| `Products` × `InventoryLocations` ← `InventoryStocks` | صف واحد لكل زوج، وحد انخفاض، وقيود الفعلي والمحجوز |
| `InventoryStocks` ← `StockMovements` | الحركات مرتبطة بالزوج المخزني. سجل غير قابل للتعديل والحذف. الحركة المقابلة تشير إلى أصلها مرة واحدة |
| `Products` × `InventoryLocations` ← `InventoryAdjustments` | الطالب وصاحب القرار من `Users`، مفتاحا طلب وقرار فريدان ضمن هوية المنفذ، ومرجع اختياري للحركة الأصلية ومرجع لنتيجة الاعتماد |

يقارن `xmin` إصدارات المنتج والرصيد. يستخدم الفحص المؤجّل لهوية معاملة PostgreSQL العليا `RecordedTransaction` لربط تغيّر الرصيد بالحركة الموافقة، ويقيّد دور التشغيل أعمدة الإدخال والتحديث. فهارس التصنيف والمرجع والترتيب والموقع والحركات تدعم استعلامات الصفحة. [صلاحيات التشغيل](POSTGRESQL_SETUP.md) · [ترحيل ونتائج Phase 04](PHASE_04_REPORT.md)

## إضافات Phase 05

| الجدول | العلاقة والغرض |
|---|---|
| `StockRequests` | رقم فريد، منشئ من `Users`، مستودع مصدر وقسم وجهة من `InventoryLocations`، حالة ونسخة `xmin` |
| `StockRequestLines` | طلب ومتغير SKU، فريدان معاً. حجز البند = المعتمد ناقص المشحون والملغى |
| `StockTransfers` | دفعات شحن واستلام وفرق وإرجاع وفقد. الدفعات التابعة تشير إلى شحنة من الطلب نفسه. تفرد المرجع لكل طلب ونوع |
| `StockTransferLines` | البنود والكميات وإسناد الاستلام أو التسوية إلى بند شحنة من SKU والطلب نفسيهما |
| `StockRequestEvents` | سجل الحالات والتوصيات ونتيجة الأمر. يتفرّد مفتاح الإعادة لكل منفذ ويُقارن ببصمة الأمر |

يفرض PostgreSQL اتجاه المسار والقيود المرجعية وحدود الكمية والحجز المؤجّلة إلى نهاية المعاملة. يزيد استلام القسم رصيده، وتعيد تسوية إرجاع مؤكدة الوحدات إلى المستودع. تُسجَّل خسارة الطريق كفرق مُعتمد مرتبط بالشحنة، مع تدقيق صريح. لا تدخل الوحدات العابرة في الفعلي أو المتاح. [استعادة وترقية Phase 05](PHASE_05_REPORT.md)

## إضافات Phase 06

الترحيل `20261214014023_PurchasingSuppliersV3` يضيف `Suppliers` و`PurchaseOrders` و`PurchaseOrderLines` و`PurchaseReceipts` و`PurchaseReceiptLines` و`PurchaseEvents`. كود المورد ورقمه الضريبي عند إدخاله فريدان. لكل أمر رقم فريد ومستودع ومورد ومنشئ، وترتبط بنوده بمنتجات SKU فريدة داخل الأمر. تخزّن أسعار الوحدة في `bigint` بوحدة kuruş، وتُحسب المجاميع على الخادم. يفصل النظام بين الكمية المطلوبة والمعتمدة والمستلمة والملغاة.

يتفرّد رقم وثيقة الاستلام ضمن المورد ويرتبط بند الدفعة ببند من الأمر نفسه وبحركة المخزون من نوع `PurchaseReceipt`. تحمي قيود مؤجلة تطابق كميات الدفعات مع عداد الاستلام، وهوية المنتج والمستودع والحركة داخل المعاملة. يُسمح بحذف بند المسودة عند تعديلها، وتحمي القاعدة البنود المرسلة ودفعات الاستلام. يمكن الرجوع إلى حركة تصحيح منفصلة من بند الإيصال. يظل إجمالي الاستلام التاريخي كما ثبت. [صلاحيات التشغيل](POSTGRESQL_SETUP.md) · [نتائج الترقية](PHASE_06_REPORT.md)

## إضافات Phase 07

يضيف `20261214033434_SalesCashierReturnsV3` جداول `SaleOrders` و`SaleOrderLines` و`RegisterSales` و`RegisterSaleLines` و`SaleSlips` و`SaleRefunds` و`SaleRefundLines` و`SalesEvents`. يتفرّد البيع لكل طلب، والإيصال لكل بيع، ومفتاح الإعادة لكل منفّذ. ترتبط بنود المرتجع ببند من البيع نفسه وتبقى أسعارها تاريخية. تربط قيود PostgreSQL المؤجّلة البيع والمرتجع بحركات نفس المعاملة، وتتحقق من إجمالي البيع وعدد بنوده والحد الإجمالي المرتجع.

تسجل الحالة `Damaged` في بند مرتجع معتمد مستقل عن رصيد البيع؛ حركة `DamagedReturn` توثّق الاستلام بقيمة تغيّر فعلية صفر. يمكن الاطلاع على الكمية من بنود المرتجعات التالفة. لا يُدرج التالف في `InventoryStocks` ولا يُسوّى في مسار البيع. [تقرير المرحلة](PHASE_07_REPORT.md)

## إضافات Phase 08

أضاف الترحيل `20261214091959_NotificationsReportsV3` جداول `NoticeOutbox` و`Notifications` و`NotificationRecipients`. يرتبط الإشعار بحدث واحد، ويربط المفتاح `NoticeId + UserId` كل مستلم بحالة قراءة مستقلة وتوقيت `ReadAt`. تسرّع الفهارس استرداد عناصر العامل، وفرز الإشعارات، وطلبات غير المقروء.

يكتب محفّز التدقيق المؤجّل الحدث داخل معاملة الوثيقة، ويكتب محفّز الأرصدة تنبيه الحد عند الانتقال من المتاح فوق الحد إلى المتاح عند الحد أو دونه، بما في ذلك تغيّر المحجوز أو إعادة ضبط الحد. لا تولّد القراءة أو التهيئة الأولية تنبيهاً. يعالج العامل السجلات بقفل `FOR UPDATE SKIP LOCKED`. يثبّت الإشعار ومستلميه قبل محاولة الإشارة، ويسجل توقيت المحاولة التالية والخطأ المختصر عند التعذر. [إعداد PostgreSQL](POSTGRESQL_SETUP.md)
