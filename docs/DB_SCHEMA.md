# مخطط PostgreSQL المنفّذ — Phase 02

تستخدم خدمة API المخطط `sfi_v3` وسجل EF Core الخاص به. أنشأ ترحيل `20261212231621_FoundationV3` خمسة عشر جدول أعمال، إضافة إلى سجل الترحيلات. يحدد [النموذج العام](DATABASE.md) نطاق الوحدات اللاحقة.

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
| الهوية | تحفظ `Users` الحالة والدور وتجزئة الاعتماد والنسخة الأمنية، وتفرد اسم الدخول المعياري. الفهرس الجزئي `UX_Users_OnePrimaryManager` يمنع حساباً ثانياً بدور المدير. بقية الأدوار تقبل حسابات مستقلة متعددة. قيد `StoreAuthority` يسمح بصف واحد له مرجع مستخدم وتبقى تهيئته والتحقق من دوره وحالته في Phase 03. |
| الطلبات والتفويض | `EmployeeRequests` يحفظ الدور المطلوب منفصلاً وطلباً مفتوحاً واحداً للحساب، ويستبعد دور المدير. `UserPermissions` يقيّد المنح بالمانح والمستفيد والإذن والموقع والمدة، ويمنع المنح الذاتي والمنح المفتوح المكرر. تضيف Phase 03 قرارات الحسابات والتوصيات وسياسات تفويض المدير والجلسات. |
| الكتالوج | `Products` يمثل SKU لقطعة بلون ومقاس محددين. يفرض PostgreSQL صيغة SKU المعيارية وتفردها وأسعار TRY بالكروش غير السالبة. ترتبط المنتجات بـ `Categories`، والأقسام بـ `InventoryLocations` على حدة. |
| الأرصدة والحركة | مفتاح `InventoryStocks` مركب من المنتج والموقع. يفرض PostgreSQL `0 ≤ Reserved ≤ OnHand`. نظام `xmin` يتيح رفض حفظ تعديل مبني على نسخة قديمة. تحمل الحركة FK إلى الرصيد، ومرجعاً فريداً، وكمية قبل/بعد متسقة. سجل التدقيق يحفظ مرجع العمل والفاعل والموقع عند وجودهما. |

## الوحدات التالية

- **Phase 03** تكمل الهوية بالجلسات واعتماد الحسابات وتوصيات المساعد، وتنفّذ إنشاء المدير ونقل المسؤولية بإبطال الجلسات ومعاملة واحدة.
- **Phase 05** تضيف طلبات التزويد وبنودها والحجوزات والشحنات والاستلام الجزئي. تستخدم أرصدة الأساس وتقيّد مراجع الدفعات والكميات بالبنود.
- **Phase 06** تضيف الموردين وأوامر الشراء وبنودها ووثائق الاستلام الجزئي.
- **Phase 07** تضيف طلبات البيع وبنودها والمبيعات والدفعات التشغيلية والإيصالات والمرتجعات. نطاق V3 للدفعات هو تسجيل العملية داخل المتجر. تبقى خدمات الدفع الإلكتروني الخارجية خارج هذه المرحلة. يرتبط كل بيع بطلب فريد، ويُلحق الإيصال والخصم ومرجع الإعادة بالحفظ نفسه.
- **Phase 08** تكمل outbox والإشعارات والمستلمين وحالة القراءة وربط SignalR.

تستخدم أوامر المراحل التالية معاملات قصيرة، وتحقق الكمية بتحديث مشروط، وتقفل المستندات والصفوف بترتيب ثابت عند الحاجة، وتحفظ الأثر والتدقيق ونتيجة الإعادة معاً. المرحلة الحالية أثبتت قيد الحركة الفريدة ورفض التعديل المتزامن المتأخر. [تصميم API](API_DESIGN.md) · [دليل الترحيل والاختبار](DB_CONVERSION_REPORT.md)
