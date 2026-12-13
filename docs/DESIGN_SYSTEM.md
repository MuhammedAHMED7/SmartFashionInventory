# Crimson Noir — SmartFashionInventory visual identity v2

> **V3 uygulama notu.** لوحة Crimson Noir المعتمدة كأساس تبقى أدناه. التنفيذ البصري الشامل له مرحلة **Phase 09** بعد الموافقة، وفق [مسودة V3](MVP_V3_DRAFT.md) و[خطة المراحل](PHASES.md).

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

### Dark-mode optional tokens
- Main canvas `#17191F`, cards `#23262E`, elevated `#2B3039`, dividers `#363D48`, text `#F3F5F8`, muted `#AAB2C0`, sidebar `#0C0D10`, crimson buttons `#B91C35`. Only add dark mode after light mode is correct and verified end-to-end, not as MVP requirement.

## 3. Typography, spacing and geometry
- Font: Segoe UI Variable if available, else Segoe UI; no web font import. Section headings 20–24px equivalent, page title 26–30, body 13–14, grid rows 12–13, captions 11–12, consistent DPI scaling. All typography tested on Turkish characters İ, ı, ğ, ş, ü, ö, ç.
- 4/8 spacing grid: sidebar 240px expanded (can collapse to ~70px); header ~64px; work content padding 24px desktop and 16px on narrow widths; cards spacing 16px; border radius 8–12px (where supported); grid row height 36–42px; modal widths 480–720px depending content. Minimal shadows and no glassmorphism over text.
- Minimum supported work area 1366×768 at 100–150% Windows DPI, reasonable adaptation at 1920×1080; table columns can hide to horizontal scroll, but edit/save/cancel remain visible.

## 4. Shared desktop layout and role workspaces

ينفتح مسار **Personel Girişi** مع **Kaydol**، ويحتفظ **Yönetim Girişi** بمسار دخول المدير الرئيسي. يظهر بعد المصادقة إطار DevExpress مشترك بشريط جانبي وتنقل حسب الصلاحيات، وهوية المستخدم والدور والموقع وحالة الإشعارات. تستعمل اللوحات العناصر المشتركة ومؤشرات من بيانات API المؤكدة. تعرض الواجهة حالة انقطاع الخادم وإعادة الاتصال ورسالة **İşlemin sonucu bekleniyor** عند تعليق نتيجة كتابة. تعرض الإشعار اللحظي في Phase 08، وتسترجع الإشعارات غير المقروءة عبر API بعد الاتصال.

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

- في Phase 09 تُدار ألوان الهوية والخط والمسافات والحالات والأيقونات من طبقة سمات مركزية. تستخدم النوافذ والقوائم والأزرار وبطاقات التقارير عناصر مشتركة، وتأخذ كل لوحة بياناتها وأذونها من الخدمات. يمكن تعديل السمة مركزياً مع بقاء عناصر Designer وملفات `.resx` قابلة للتحرير.
- في **Personel Girişi** و**Yönetim Girişi** تظهر الوجهة مع **Giriş Yap**. يظهر **Kaydol** للموظفين، ويعرض الدور المطلوب وحالة انتظار الاعتماد. استخدم بطاقة سطح فاتح، وحقل كلمة مرور قابل للإظهار، وتركيزاً مرئياً، ورسالة تحقق تركية بجانب الحقل.
- تستعمل الشاشات نفس بنية العناوين والفلاتر وحالات الخطأ والفراغ والتحميل. تميّز بطاقات المخزون بين `Mevcut` و`Rezerve` و`Kullanılabilir` و`Yolda` بالنص والرمز واللون. يعرض الصندوق نموذج تأكيد بيع مع السعر النهائي وتحديث حالة الطلب.
- شاشات التقارير وبيانات اللوحات ملائمة لدور وموقع، ومؤشر الإشعار قابل للوصول بالكيبورد. دليل Gemini يعرض مرشحات ونتيجة تقديرية وحالات خطأ تتسق مع السمة. تطبيق الذكاء الاصطناعي نفسه في Phase 10.

## 6. DevExpress mapping
- Form shells: `XtraForm` / `FluentDesignForm` only if compatibility confirmed; `AccordionControl` / `NavigationFrame` as appropriate.
- Tables: `GridControl` + `GridView`; editors: `TextEdit`, `LookUpEdit`, `SearchControl`, `SpinEdit`, `ComboBoxEdit`; buttons: `SimpleButton`; validation: `DXErrorProvider` or built-in appropriate validation; charts: `ChartControl`; status badges: supported appearance styles, accessible text.
- Use theme WXI or compatible skin and explicit shared token styles; avoid manual owner-draw if accessibility/Designer suffers. Icons can be embedded SVG resources with licensing.

## 7. Interaction and QA rules
- Hierarchy: page title + 1-sentence subtitle, filter/action toolbar, content, feedback. No fake tabs, dead buttons, walls of cards or overloaded sidebar.
- Input: labels visible, placeholders supplementary, required markers explained, errors next to field and preserve input, safe Esc cancel, Enter action only when appropriate, tab order, shortcuts and tooltips. No blocking synchronous service calls.
- Feedback: success toast after persisted writes, field error before request, in-progress busy state, retryable failures, irreversible delete confirmation.
- Charts: honest data aggregation, proper period/units, no combined unrelated axes, useful labels and empty state.
- Accessibility: large enough hit areas, proper contrast, unmistakable focus, no color-only indications, localized accessible descriptions where supported, reduce motion.
- Before completion: capture screenshots for each changed form at 1366x768 and 1920x1080; test 100/125/150% Windows DPI.

## 8. Skill usage — Phase 09
This visual contract draws on the **approach** of UI UX Pro Max (design-system reasoning, UX checks, industry color/typography guidance), not on an imported React/web theme. Upstream README: https://github.com/nextlevelbuilder/ui-ux-pro-max-skill. Student may install separately in Codex with the official CLI; do not assert installed unless verified.

راجع [دليل UI/UX Pro Max](SKILL_SETUP.md) و[V3-T23–T24](TESTING.md) قبل تطبيق Phase 09.
