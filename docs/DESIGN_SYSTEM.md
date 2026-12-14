# Crimson Noir — SmartFashionInventory design system

> **V3 uygulama notu.** لوحة Crimson Noir المعتمدة كأساس تبقى أدناه. نُفذ التصميم البصري في **Phase 09** ضمن نطاق التحقق المحلي، وفق [مسودة V3](MVP_V3_DRAFT.md) و[خطة المراحل](PHASES.md).

## 1. Brand idea
An elegant, confident fashion-retail stock manager: **Crimson Noir**. Red + black are the unmistakable brand; bright neutral working surfaces keep forms readable; muted metal/champagne warms the fashion context; emerald and amber communicate operational status. Avoid a solid red/black page. Professional DevExpress Windows desktop application with efficient, dense data surfaces. Turkish UI.

## 2. Color tokens (HEX)
| Token | Light theme | Intended use |
|---|---|---|
| brand.ink | `#111318` | Sidebar background, logo wordmark, headings |
| brand.crimson | `#B91C35` | Primary CTA background with WHITE text (contrast ~6.4:1) |
| brand.redAccent | `#D92D42` | Selection stripe, small badges/decor, hover accent; avoid tiny text on white |
| brand.maroon | `#7D1528` | Pressed CTA and accessible dark highlights |
| brand.champagne | `#D7B08A` | Warm fashion accents, small chart category accent (not primary text on white) |
| bg.canvas | `#F6F7F9` | Desktop workspace |
| bg.surface | `#FFFFFF` | Cards, forms, grid backgrounds |
| bg.subtle | `#E9ECF0` | Selected soft segments, dividers |
| text.primary | `#20242C` | Body and labels |
| text.secondary | `#596477` | Supporting metadata (check legibility) |
| border.default | `#DCE1E8` | Hairline borders |
| status.success | `#14866D` | Successful completed transactions/in-stock status |
| status.warning | `#AD6500` | Low stock; also use icon and label |
| status.danger | `#B91C35` | Destructive action, zero stock; always with label/icon |
| status.info | `#245B9C` | Neutral informational feedback (contrasting brand red) |

Do not apply white text over `#D7B08A`. Check actual foreground/background pairs for WCAG-like >=4.5:1 normal text and >=3:1 large/icon visuals where possible; Windows accessibility also requires visible keyboard focus. Color is never the sole signal.

### Light and dark themes

- Phase 09 supports both light and dark themes with the same workflows and centralized tokens. Validate contrast in both themes before acceptance. Dark starting values are canvas `#17191F`, cards `#23262E`, elevated surface `#2B3039`, dividers `#363D48`, primary text `#F3F5F8`, muted text `#AAB2C0`, sidebar `#0C0D10`, and primary buttons `#B91C35`. Verify enabled, hover, focus, selected, disabled and status appearances for each theme.

## 3. Typography, spacing and geometry
- Font: Segoe UI Variable if available, else Segoe UI; no web font import. Section headings 20–24px equivalent, page title 26–30, body 13–14, grid rows 12–13, captions 11–12, consistent DPI scaling. All typography tested on Turkish characters İ, ı, ğ, ş, ü, ö, ç.
- 4/8 spacing grid: sidebar 240px expanded (can collapse to ~70px); header ~64px; work content padding 24px desktop and 16px on narrow widths; cards spacing 16px; border radius 8–12px (where supported); grid row height 36–42px; modal widths 480–720px depending content. Minimal shadows and no glassmorphism over text.
- Test on displays at 1366×768 and 1920×1080 with 100%, 125% and 150% Windows scaling and when moving a window between monitors with different scaling. Layout uses the available work area. Use docking, responsive rows or columns and scrolling where needed so edit, save, cancel and recovery actions remain reachable. [Windows Forms automatic scaling](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/forms/autoscale)

## 4. Shared desktop layout and role workspaces

ينفتح مسار **Personel Girişi** مع **Kaydol**، ويحتفظ **Yönetim Girişi** بمسار دخول المدير الرئيسي. يظهر بعد المصادقة إطار DevExpress مشترك بشريط جانبي حديث قابل للطي وتنقل حسب الصلاحيات، وهوية المستخدم والدور والموقع وحالة الإشعارات. تستعمل اللوحات العناصر المشتركة ومؤشرات من بيانات API المؤكدة. تعرض الواجهة حالة انقطاع الخادم وإعادة الاتصال ورسالة **İşlemin sonucu bekleniyor** عند تعليق نتيجة كتابة. تعرض الإشعار اللحظي في Phase 08، وتسترجع الإشعارات غير المقروءة عبر API بعد الاتصال.

| الدور | لوحة العمل |
|---|---|
| Mağaza Yöneticisi | Yönetim Paneli، قرارات الاعتماد والصلاحيات وتدقيق وتقارير المتجر. |
| Yönetici Yardımcısı | Yönetici Yardımcısı Paneli، طوابير المراجعة والتوصيات والأعمال المفوضة. |
| Reyon Sorumlusu | Reyon Paneli، توفر رصيد القسم وطلبات التزويد واستلامه. |
| Satıcı | Satıcı Paneli، الكتالوج ودليل المقاسات وطلبات البيع إلى الصندوق. |
| Kasiyer | Kasa Paneli، طابور طلبات البيع والتأكيد والإيصالات والمرتجعات. |
| Depo Sorumlusu | Depo Paneli، الحجز والشحن والاستلام الفعلي من الموردين. |
| Satın Alma Görevlisi | Satın Alma Paneli، الموردون وأوامر الشراء وحالاتها. |

## 5. Shared theme and screens

- منذ الأعمال اللاحقة لهذه المراجعة، تتولى النوافذ العرض والربط والتنقل. يقرر API حالات الأعمال والمصادقة والصلاحيات والمواقع. اعتمد مكوّنات عرض قابلة لإعادة الاستخدام بعقود مستقرة لتسهيل استبدال شكل النافذة. تُهيّأ اتصالات الخدمات عند التشغيل، ويعمل Designer ببيانات عرض اصطناعية بعيداً عن الجلسات والاتصال بالخادم. تُحفظ ملفات `.Designer.cs` و`.resx` قابلة للتحرير.
- في Phase 09 تُدار ألوان الهوية والخطوط والمسافات والأيقونات SVG وأنماط الحالات والمكونات من نظام تصميم مركزي. خزن SVG المسموح توزيعها في موارد موحدة واستخدم أسماء وظيفية للأيقونات مع تسميات تركية. تعرض الواجهة اسم المتجر وشعاره من إعداد عرض واحد بقيم Crimson Noir الافتراضية. تؤجل إدارة العلامة الدائمة من الخادم إلى [الخطة التجارية](COMMERCIAL_READINESS.md).
- في **Personel Girişi** و**Yönetim Girişi** تظهر الوجهة مع **Giriş Yap**. يظهر **Kaydol** للموظفين، ويعرض الدور المطلوب وحالة انتظار الاعتماد. استخدم بطاقة سطح فاتح، وحقل كلمة مرور قابل للإظهار، وتركيزاً مرئياً، ورسالة تحقق تركية بجانب الحقل.
- تستعمل الشاشات نفس بنية العناوين والفلاتر وحالات الخطأ والفراغ والتحميل. تميّز بطاقات المخزون بين `Mevcut` و`Rezerve` و`Kullanılabilir` و`Yolda` بالنص والرمز واللون. يعرض الصندوق نموذج تأكيد بيع مع السعر النهائي وتحديث حالة الطلب.
- تعتمد الجداول المتقدمة الفرز والبحث والترشيح والترقيم المناسب لعقد API الحالي، مع استعادة التركيز بعد التحديث. تستخدم بطاقات المنتجات صوراً مصغّرة وبديل عرض عند غياب الصورة، وتربط المنتج بالأمر المسموح به. تعرض اللوحات مخططات تفاعلية بفترة ووسيلة إيضاح ووحدات واضحة وملخص قابل للوصول، مع بيانات التقارير المسموح بها للدور والموقع.
- يعرض مركز الإشعارات حالة القراءة والفراغ والانقطاع وإجراءات الانتقال المسموحة. تُعتمد بيانات الإشعارات من Phase 08. دليل Gemini يعرض مرشحات ونتيجة تقديرية وحالات خطأ تتسق مع السمة، وتطبيق الذكاء الاصطناعي في Phase 10.

## 6. DevExpress mapping
- Form shells use `XtraForm` or `FluentDesignForm` after a Designer and DPI check. Use `AccordionControl` for collapsible navigation and `NavigationFrame` to host role views where appropriate. [DevExpress navigation controls](https://docs.devexpress.com/WindowsForms/114552/controls-and-libraries/navigation-controls)
- Tables: `GridControl` + `GridView`; editors: `TextEdit`, `LookUpEdit`, `SearchControl`, `SpinEdit`, `ComboBoxEdit`; buttons: `SimpleButton`; validation: `DXErrorProvider` or built-in appropriate validation; charts: `ChartControl`; status badges: supported appearance styles, accessible text.
- Select a supported DevExpress skin for each appearance and use shared tokens for application-specific styling. Prefer built-in keyboard and Designer support. Use `GridControl` with `TileView` or a reusable panel for product cards where layout and accessibility are verified. [DevExpress TileView](https://docs.devexpress.com/WindowsForms/114728/controls-and-libraries/data-grid/views/tile-view)

## 7. Interaction and QA rules
- Hierarchy: page title + 1-sentence subtitle, filter/action toolbar, content, feedback. No fake tabs, dead buttons, walls of cards or overloaded sidebar.
- Input: labels visible, placeholders supplementary, required markers explained, errors next to field and preserve input, safe Esc cancel, Enter action only when appropriate, tab order, shortcuts and tooltips. No blocking synchronous service calls.
- Feedback: success toast after persisted writes, field error before request, in-progress busy state, retryable failures, irreversible delete confirmation.
- Charts: honest data aggregation, proper period/units, no combined unrelated axes, useful labels and empty state.
- Accessibility: large enough hit areas, proper contrast, unmistakable focus, no color-only indications, localized accessible descriptions where supported, reduce motion.
- Before Phase 09 acceptance, open each changed form in Designer, run keyboard-only scenarios in both themes, switch DPI across monitors, change shared typography and branding using sample data, and record screenshots and outcomes in V3-T23–T24.

## 8. Skill usage — Phase 09
استُخدمت UI/UX Pro Max محلياً لمراجعة تدفقات المتجر وكثافة البيانات والتباين والتركيز المرئي، وتطبيق العناصر المناسبة على DevExpress WinForms. [Official UI/UX Pro Max repository](https://github.com/nextlevelbuilder/ui-ux-pro-max-skill)

راجع [دليل UI/UX Pro Max](SKILL_SETUP.md) و[V3-T23–T24](TESTING.md).

## 9. تطبيق Windows

- تتولى `Presentation/CrimsonTheme.cs` لوحة الألوان والخط والمسافات ومحاذاة الحقول والأيقونات. يوفر `CrimsonForm` طبقة سمات موحّدة مع DevExpress WXI للفاتح وOffice 2019 Black للداكن. تحتفظ `StaffUi` بمصانع المدخلات والأزرار، وتستقبل نوافذ التقارير والإيصالات بيانات العرض عبر العقود القائمة.
- يستخدم الغلاف `XtraForm` و`SimpleButton` و`SvgImageBox` وتخطيط WinForms قابل للتوسّع مع DPI. تبقى الصفحات في مساحة العمل عند التبديل أو الطي. يسترجع مركز الإشعارات محتواه عبر API قبل عرض تنبيه `AlertControl`.
- يحفظ `DesktopAppearance` الاسم المحلي والسمة ونسخة الشعار بعد التحقق من نوعها وحجمها. تبقى ملفات العرض خارج المستودع. مصدر الأيقونات `CrimsonIcons.cs` أصلي، ولا توزع حزمة خط أو صوراً خارجية. [دليل الصور](screenshots/phase09/README.md)

في Phase 11 استُخدمت UI/UX Pro Max لمراجعة المخططات والفلاتر والجداول. تُعرض المواقع أسفل مخططها في السمتين. يستخدم الكاشير أعمدة محددة العرض ورقماً موجزاً، مع تحرير عرض للرقم الكامل وتحديده للنسخ. يُستخدم تمرير DevExpress في بطاقات المؤشرات ودليل المقاسات. [صور Windows](screenshots/phase11/README.md)
