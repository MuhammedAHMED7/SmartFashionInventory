# PostgreSQL ونموذج العلاقات — MVP V3

**الحالة** مخطط V3 المنطقي للوحدات الحالية والقادمة. يوثق [DB_SCHEMA](DB_SCHEMA.md) الجداول التي أنشأها Phase 02 فعلياً. يستخدم التنفيذ `EmployeeRequests` و`UserLocationAssignments` و`Products` و`InventoryStocks` و`StockMovements` للأسماء المنطقية المقابلة. تبقى سلسلة Npgsql التاريخية ومصدر Neon القديم محفوظين. [مراجعة الترحيلات والإعداد](POSTGRESQL_SETUP.md)

## مخطط العلاقات المقترح

### الهوية والصلاحيات

~~~mermaid
erDiagram
    ROLES |o--o{ USERS : assigned_role
    ROLES ||--o{ ROLE_PERMISSIONS : includes
    PERMISSIONS ||--o{ ROLE_PERMISSIONS : listed_in
    USERS ||--o{ USER_PERMISSIONS : recipient
    USERS ||--o{ USER_PERMISSIONS : grantor
    PERMISSIONS ||--o{ USER_PERMISSIONS : delegated_permission
    INVENTORY_LOCATIONS |o--o{ USER_PERMISSIONS : restricts_scope
    USERS ||--o{ USER_WORK_LOCATIONS : assigned_user
    INVENTORY_LOCATIONS ||--o{ USER_WORK_LOCATIONS : assigned_location
    DEPARTMENTS |o--o{ INVENTORY_LOCATIONS : owns
    USERS ||--o{ ACCOUNT_REQUESTS : applicant
    ROLES ||--o{ ACCOUNT_REQUESTS : requested_role
    USERS |o--o{ ACCOUNT_REQUESTS : final_decider
    ACCOUNT_REQUESTS ||--o{ ACCOUNT_REQUEST_REVIEWS : has
    USERS ||--o{ ACCOUNT_REQUEST_REVIEWS : assistant_reviewer
    USERS ||--o| STORE_AUTHORITY : current_primary_manager
    USERS ||--o{ SESSIONS : authenticates
    USERS |o--o{ AUDIT_LOGS : actor
    INVENTORY_LOCATIONS |o--o{ AUDIT_LOGS : operation_scope
    USERS ||--o{ IDEMPOTENCY_OPERATIONS : submits
~~~

| السجل | المفاتيح والحقول الأساسية |
|---|---|
| `Users` و`Roles` | مستخدم له معرف واسم كامل واسم دخول معياري فريد وتجزئة اعتماد وحالة ونسخة أمنية. يظل `RoleId` فارغاً للحساب المعلّق. معرفات الأدوار السبعة ثابتة. الأدوار الستة غير الرئيسية تستوعب عدة مستخدمين مستقلين. |
| `Permissions` و`RolePermissions` | إذن ثابت بالرمز وتصنيف خاص بالمدير أو قابل للتفويض أو عادي، مع تفرد ربط الدور بالإذن. |
| `UserPermissions` و`UserWorkLocations` | منح محدد للحساب والإذن والنطاق المصرح، مع معرّف المانح وأوقات البدء والانتهاء أو الإلغاء وسببها. للحساب مواقع عمل متعددة بعلاقة مركبة فريدة، وتتحقق الخدمة من تقاطع الموقع والإذن. يُضبط تفرد المنح المفتوحة، العامة أو محددة الموقع، مع الحفاظ على التاريخ. |
| `Departments` و`InventoryLocations` | القسم مستقل عن التصنيف التسويقي. لكل موقع نوع وحالة، ويمكن ربطه بقسم. قيد النقل والتالف لا يعدان ضمن المتاح للبيع. |
| `AccountRequests` و`AccountRequestReviews` | طلب واحد مفتوح لكل حساب، ودور مطلوب غير رئيسي، وحالة وقرار نهائي وهوية المدير وسببه. لكل مساعد سجل توصيته المستقل. توصيات شراء أو مرتجع ترتبط بمستنداتها. |
| `StoreAuthority` | صف وحيد بمعرف ثابت، يشير إلى المدير النشط. يُنشأ في المعاملة الأولى للتهيئة، وتتحقق الخدمة من المؤشر والدور والحالة. |
| `Sessions` و`AuditLogs` | جلسة مستقلة لكل جهاز مرتبطة بنسخة أمنية وبصمات الرموز وحالة الإلغاء والانتهاء. التدقيق يحفظ الفاعل، أو نظاماً موثقاً، والموقع والمرجع والنتيجة والوقت UTC دون أسرار. |
| `IdempotencyOperations` | مفتاح فريد للمستخدم ونوع الأمر ومفتاح الإعادة، مع بصمة الحمولة والهدف ومرجع النتيجة وحالتها. |

قيد جزئي فريد ثابت على دور **Mağaza Yöneticisi** يمنع أي مستخدم ثانٍ بهذا الدور مهما كانت الحالة. يفرض قيد على الطلبات العامة استبعاد معرف ذلك الدور. يثبت مؤشر المسؤولية فقط في عملية خادم مخوّلة. بعد التهيئة، يمنع حذف المؤشر أو تعطيل المدير قبل نقل المسؤولية؛ يقفل الخادم صف المؤشر لتسلسل النقل ويوحّد تحديث الدور والإسناد وإلغاء الجلسات والتدقيق في معاملة واحدة. بعد اعتماد الدور والمواقع، يقتصر دخول المدير على **Yönetim Girişi**، ودخول الآخرين على **Personel Girişi**. [سياسات الهوية والاسترداد](SECURITY.md) · [الفهارس الجزئية في PostgreSQL](https://www.postgresql.org/docs/current/indexes-partial.html)

### مستندات المتجر والمخزون

~~~mermaid
erDiagram
    CATEGORIES ||--o{ PRODUCT_VARIANTS : classifies
    PRODUCT_VARIANTS ||--o{ INVENTORY_BALANCES : stocked
    INVENTORY_LOCATIONS ||--o{ INVENTORY_BALANCES : holds
    INVENTORY_BALANCES ||--o{ INVENTORY_MOVEMENTS : records
    USERS |o--o{ INVENTORY_MOVEMENTS : acts
    INVENTORY_LOCATIONS ||--o{ STOCK_REQUESTS : supplies
    INVENTORY_LOCATIONS ||--o{ STOCK_REQUESTS : requests
    STOCK_REQUESTS ||--|{ STOCK_REQUEST_LINES : has
    PRODUCT_VARIANTS ||--o{ STOCK_REQUEST_LINES : requested
    STOCK_REQUEST_LINES ||--o{ STOCK_RESERVATIONS : reserves
    INVENTORY_BALANCES ||--o{ STOCK_RESERVATIONS : allocated_from
    STOCK_REQUESTS ||--o{ SHIPMENTS : ships
    SHIPMENTS ||--|{ SHIPMENT_LINES : contains
    STOCK_REQUEST_LINES ||--o{ SHIPMENT_LINES : fulfills
    SHIPMENTS ||--o{ STOCK_RECEIPTS : received_in
    STOCK_RECEIPTS ||--|{ STOCK_RECEIPT_LINES : contains
    SHIPMENT_LINES ||--o{ STOCK_RECEIPT_LINES : reconciles
    SUPPLIERS ||--o{ PURCHASE_ORDERS : supplies
    PURCHASE_ORDERS ||--|{ PURCHASE_ORDER_LINES : has
    PRODUCT_VARIANTS ||--o{ PURCHASE_ORDER_LINES : bought
    PURCHASE_ORDERS ||--o{ PURCHASE_RECEIPTS : received_in
    PURCHASE_RECEIPTS ||--|{ PURCHASE_RECEIPT_LINES : contains
    PURCHASE_ORDER_LINES ||--o{ PURCHASE_RECEIPT_LINES : reconciles
    USERS ||--o{ SALE_REQUESTS : salesperson
    INVENTORY_LOCATIONS ||--o{ SALE_REQUESTS : checkout_location
    SALE_REQUESTS ||--|{ SALE_REQUEST_LINES : has
    PRODUCT_VARIANTS ||--o{ SALE_REQUEST_LINES : requested
    SALE_REQUESTS ||--o| SALES : confirms
    USERS ||--o{ SALES : cashier
    SALES ||--|{ SALE_LINES : contains
    PRODUCT_VARIANTS ||--o{ SALE_LINES : sold
    SALES ||--o| SALE_INVOICES : documents
    SALES ||--o{ SALE_RETURNS : corrected_by
    SALE_RETURNS ||--|{ SALE_RETURN_LINES : contains
    SALE_LINES ||--o{ SALE_RETURN_LINES : reverses
    OUTBOX_EVENTS ||--o| NOTIFICATIONS : materializes
    NOTIFICATIONS ||--o{ NOTIFICATION_RECIPIENTS : delivered_to
    USERS ||--o{ NOTIFICATION_RECIPIENTS : recipient
~~~

| الوحدة | العلاقات وضوابطها |
|---|---|
| الكتالوج والرصيد | SKU معياري فريد. مفتاح الرصيد `ProductVariantId + InventoryLocationId` مع فعلي ومحجوز وحد تنبيه. تحفظ الحركات مرجع المستند والبند والرصيد قبل/بعد ولقطة تعريف المنتج عند الحاجة. يختبر التطبيع مع الحروف التركية. تستخدم المبالغ أصغر وحدة TRY صحيحة، وتستخدم الوقائع التشغيلية UTC و`timestamptz`. |
| التزويد | يربط الطلب موقع المصدر بالوجهة والحجز بالبند والرصيد. للشحن والاستلام دفعات مستقلة؛ مجموع المقبول لا يزيد على المرسل، ومجموع المرسل لا يزيد على المحجوز للطلب. تتابع الكميات قيد النقل حتى الاستلام أو تسوية مدققة. |
| المشتريات | مورد وأمر وبنود وسعر وقت العملية، وموقع استلام، وتوصية واعتماد موثقان. الاستلام على دفعات بمرجع فريد ضمن الأمر، ولا يتجاوز المقبول الرصيد المتبقي من البند. |
| البيع والمرتجع | طلب البائع لا يحجز. ينشئ تأكيد الكاشير بيعاً واحداً لكل طلب وإيصالاً واحداً مرقماً فريداً من تسلسل الخادم، مع بند وسعر لحظة البيع. الإيصال سجل تشغيلي حسب نطاق V3. المرتجعات الجزئية ترجع للبنود الأصلية ويقيد مجموعها بالمبيع، وتخضع لاعتماد المدير. |
| الإشعارات | `NoticeOutbox` تحفظ الحدث مع المعاملة، و`Notifications` له حدث فريد، و`NotificationRecipients` له مفتاح مركب ووقت القراءة. تخضع القراءة وفتح المرجع لصلاحية السجل الحالية؛ يدفع SignalR إشارة بعد الالتزام. |

## التزامن وسلامة البيانات

1. **الأرصدة**. يطبق PostgreSQL قيود `CHECK` على الكميات والمال و`0 ≤ Reserved ≤ OnHand`. في المخزون المتاح يقيد تحديث الرصيد نفسه بوجود `OnHand - Reserved` الكافي. عند بيع آخر قطعة، تنجح كتابة واحدة ويرجع للثانية تعارض. في أمر متعدد البنود تتراجع كل الكتابات والحركات والإيصال إذا فشل أي بند.
2. **المستندات**. يعتمد الخادم حالة المستند الحالية ونسخته؛ يقفل صف المستند أو يعدله شرطياً بالنسخة والحالة حتى لا يفوز قراران. تحفظ الدفعات مرجع استلام ثابتاً وفريداً في نطاق مستندها. تعيد المحاولة من جهاز آخر استخدام مرجع الدفعة نفسه، وتُفحص كميات البند المتبقية بعد قفله. تفرض القيود تفرد البيع حسب طلبه والإيصال حسب البيع والرقم. تدخل تسلسل الفاتورة فجوات ممكنة؛ يبقى الرقم فريداً.
3. **المعاملة**. يعتمد `Read Committed` مع تخطيط أقفال ثابت للصفوف، ومنها مواقع المخزون والـ SKU بترتيب ثابت. تستخدم معاملة أو قفل أقوى عند وجود قيد يعبر صفوفاً ويحتاج ذلك فعلاً. تتسق كتابة المستند والرصيد والحركات والتدقيق وoutbox ونتيجة العملية. ينفذ عامل إشعارات قابل لإعادة المحاولة الإدراج والتسليم بعد الالتزام؛ تُسوّى الأعطال العابرة بمحاولات محدودة لنفس مفتاح الطلب. [عزل المعاملات في PostgreSQL](https://www.postgresql.org/docs/current/transaction-iso.html) · [أقفال PostgreSQL](https://www.postgresql.org/docs/current/explicit-locking.html)
4. **انقطاع الاتصال**. المرجع هو حالة الالتزام المسجلة في PostgreSQL. الاستعلام عن المستند أو إعادة الأمر بمفتاحه تسترجع النتيجة الملتزمة؛ تبقى قيود الأعمال حامية حتى بعد انتهاء مدة حفظ مفاتيح الإعادة. تختبر الخطة قطع الاتصال قبل الالتزام وبعده وتزامن مفتاح الإعادة من عميلين. [بروتوكول API](API_DESIGN.md#إعادة-الطلب-عند-الانقطاع)

تحقق Phase 02 من قيود الأساس و`xmin` على PostgreSQL معزولة. تضيف المراحل الوظيفية ترحيلات مستنداتها وقيودها مع اختبارات السباق. [مراحل التنفيذ](PHASES.md) · [النسخ والاستعادة ومراجعة الترحيلات](POSTGRESQL_SETUP.md)

## الكتالوج والمخزون المنفّذان في Phase 04

يبقى `Products` جدول المتغيرات. يجمع `StyleCode` اللون والمقاس تحت نموذج واحد، ويشير كل متغير إلى التصنيف ومراجع الماركة والمقاس واللون. يُمثّل المال بقيمة `bigint` بوحدة kuruş. يشمل نسخ PostgreSQL الاحتياطي صور PNG الصغيرة في `ProductImages`. يُقرأ الرصيد لكل متغير وموقع، وتحسب الكمية المتاحة من الفعلي والمحجوز. تضيف `InventoryAdjustments` مسار الطلب وقرار المدير ونتيجته. يحمي `xmin` من التحديث المتأخر، وتربط قيود المعاملة الرصيد بالحركة وتمنع تعديل دفتر الحركات. تُترك كميات النقل وحجز الطلبات لمسار التزويد المستقل. [المخطط المنفّذ](DB_SCHEMA.md) · [دليل الاستعادة](PHASE_04_REPORT.md)

## طلبات التزويد في Phase 05

يمثّل بند الطلب حجز SKU لمستودع مصدر واحد. تحفظ كل دفعة شحن أو استلام أو تسوية بنودها ومرجعها، وتربط قيود PostgreSQL كل دفعة بالشحنة والطلب والموقع الصحيحين. تعتمد هوية الأمر على UUID وهوية الموظف وبصمة الحمولة المطبّعة. يضبط `xmin` نسخة الطلب، ويعاد التحقق من الجلسة والنطاق داخل المعاملة المشتركة قبل تعديل أي كمية. يتأثر الفعلي فقط عند الشحن أو الاستلام أو الإرجاع المؤكد. يبقى الفقد المعتمد في سجل الدفعات والتدقيق. [المخطط المنفّذ](DB_SCHEMA.md)

## مشتريات Phase 06

يحتفظ المورد المؤرشف بعلاقاته التاريخية. لا تزيد الكمية الفعلية إلا باستلام ملتزم في مستودع الأمر. يلغي قرار المدير الكمية المفتوحة فقط. يربط النظام كل بند استلام بحركة مخزون في المعاملة نفسها ويظهر الحركة المقابلة عند إقرار تصحيح وفق تسويات Phase 04. تنتقل البضائع من المستودع إلى الأقسام عبر Phase 05. [المخطط](DB_SCHEMA.md)

## Phase 07

يبقى إرسال الطلب من البائع بلا حجز. يقارن تأكيد الكاشير السعر والفعلي والمحجوز باللقطة وقت الإرسال تحت القفل المشترك؛ لا يغيّر الرصيد إذا احتاج الطلب إلى مراجعة. يُحفظ البيع والسعر وبيانات الإيصال تحت المعاملة نفسها. يعود الجزء القابل للبيع من المرتجع إلى الرصيد، وتبقى وحدات التالف ضمن البنود المعتمدة المرتبطة بحركة محايدة على الرصيد. [المخطط المنفّذ](DB_SCHEMA.md)

## المؤشرات المالية في Phase 08

تستخدم تقارير المبيعات أسعار بنود البيع المثبتة، وتُنسب القيمة إلى تاريخ التأكيد. تستخدم المرتجعات المعتمدة السعر التاريخي وتُنسب إلى تاريخ موافقة المدير. صافي الفترة يطرح المرتجعات المعتمدة خلالها من إجمالي المبيعات المثبتة خلالها. مبالغ المشتريات تعتمد كميات الاستلام الفعلي وسعر الوحدة المحفوظ. يتبع تجميع الفترة توقيت إسطنبول، ويبدأ الأسبوع الاثنين. يبدأ النطاق المدعوم من 2017. تبقى الحسابات بوحدة kuruş، ولا تُعرض قيمة المخزون أو الأرباح في هذه المرحلة. [التقرير](PHASE_08_REPORT.md)

## MVP V4 · ترحيل Phase 13

يضيف `StoreSetupAndAdministrationV4` صفين منطقيين مفردين في جدولين مستقلين. يحفظ `StoreSettings` الاسم والشعار وبيانات التواصل ورقم النسخة للتحكم بالتحديث. يحفظ `StoreSetupGrant` بصمة الرمز وزمن الانتهاء أو الاستهلاك. تبقى `StoreAuthority` وقيد `UX_Users_OnePrimaryManager` مرجع صلاحية المدير.

تتعامل وظيفة `sfi_v3.repair_pending_staff_notices(integer)` مع أحداث طلبات التسجيل المعلّقة ضمن ترحيل مثبت أو معاملة تعيين المدير أو انتقاله. تتحقق من المدير الحالي، وتلحق المستلم بالإشعار المادي، وتعيد إدراج حدث Audit/Outbox فقط عندما يغيب الموضع المناسب في السلسلة. يمنع المفتاح المركب تكرار المستلم، ويمنع قيد `AuditId` تكرار الحدث. تبقى السجلات والطلبات على حالتها الأصلية. يثبت اسم المتجر في `SaleSlips` عند البيع.

تخضع الترحيلات لصلاحية منفصلة عن التطبيق. تُراجع منح Phase 13 في [دليل PostgreSQL](POSTGRESQL_SETUP.md)، ويثبت [تقرير المرحلة](PHASE_13_REPORT.md) النسخ والاستعادة ومقارنة البيانات.
