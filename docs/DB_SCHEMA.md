# مخطط PostgreSQL المنفّذ — Phase 02 وPhase 03

تستخدم خدمة API المخطط `sfi_v3` وسجل EF Core الخاص به. أنشأ ترحيل `20261212231621_FoundationV3` خمسة عشر جدول أعمال، إضافة إلى سجل الترحيلات. وسّع ترحيل `20261213115758_StaffAuthenticationV3` جداول الهوية وأضاف أربعة جداول. يحدد [النموذج العام](DATABASE.md) نطاق الوحدات اللاحقة.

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

- **Phase 05** تضيف طلبات التزويد وبنودها والحجوزات والشحنات والاستلام الجزئي. تستخدم أرصدة الأساس وتقيّد مراجع الدفعات والكميات بالبنود.
- **Phase 06** تضيف الموردين وأوامر الشراء وبنودها ووثائق الاستلام الجزئي.
- **Phase 07** تضيف طلبات البيع وبنودها والمبيعات والدفعات التشغيلية والإيصالات والمرتجعات. نطاق V3 للدفعات هو تسجيل العملية داخل المتجر. تبقى خدمات الدفع الإلكتروني الخارجية خارج هذه المرحلة. يرتبط كل بيع بطلب فريد، ويُلحق الإيصال والخصم ومرجع الإعادة بالحفظ نفسه.
- **Phase 08** تكمل outbox والإشعارات والمستلمين وحالة القراءة وربط SignalR.

تستخدم أوامر المراحل التالية معاملات قصيرة، وتحقق الكمية بتحديث مشروط، وتقفل المستندات والصفوف بترتيب ثابت عند الحاجة، وتحفظ الأثر والتدقيق ونتيجة الإعادة معاً. أثبتت Phase 02 قيد الحركة الفريدة ورفض التعديل المتزامن المتأخر. أثبتت Phase 03 بقاء جرد التطوير دون تغيير، وقيود المدير والتوصيات والتفويضات على قاعدة اختبار مستقلة. [تصميم API](API_DESIGN.md) · [دليل الترحيل والاختبار](DB_CONVERSION_REPORT.md)
