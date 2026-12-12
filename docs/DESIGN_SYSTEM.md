# Crimson Noir — SmartFashionInventory visual identity v2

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

## 4. Screen blueprint — desktop layout
```
┌ Sidebar (dark charcoal) ─────┬ Topbar: search, breadcrumb, notifications, seller ─────────┐
│ SmartFashionInventory        │ Dashboard / Genel Bakış                                 │
│ ◆ Kırmızı logo mark          │ KPI cards (products / stock / critical / value)          │
│  Dashboard                   │ ┌ Trend chart ─────────────────┐ ┌ Stock overview ─────┐ │
│  Ürünler                     │ └──────────────────────────────┘ └─────────────────────┘ │
│  Kategoriler                 │ Product grid with thumbnails, filter row and badges       │
│  Stok İşlemleri              │ Search | Add | Export   columns SKU/Size/Price/Stock     │
│  Hareket Geçmişi             │ AI assistant as separate panel or navigation tab          │
│  Raporlar                    │                                                       │
│  Yapay Zeka Rehberi          │ Footer: current DB/offline status                         │
│  Ayarlar / Çıkış             │                                                       │
└──────────────────────────────┴───────────────────────────────────────────────────────┘
```
Cards use neutral backgrounds and clear 1–2px accents, not full red fills. Max one bright red primary action in a local action group. Primary button says `Ürün Ekle`; destructive says `Sil` and needs confirmation. Success status `Stokta` emerald, warning `Düşük Stok` amber, zero `Stok Yok` crimson. High-level counts must be calculated from the database. No invented TL sales charts without real sale events and dates.

## 5. Design inventory per screen
- **LoginForm:** centered white card, elegant brand-red narrow top border, clear `Kullanıcı Adı` / `Şifre`, show/hide password and status, no hardcoded visible demo credential in production.
- **MainForm dashboard:** dark sidebar, slim top toolbar, 4 light KPI cards, 1 stock-movement trend or useful stock bar chart, 1 category split (DevExpress ChartControl if available), latest stock movements; all numbers from DB.
- **Products:** DevExpress GridControl/GridView grouped or searchable product rows; brand/category/size/color filters, table actions, compact licensed local image or neutral placeholder; frozen useful columns, tooltips, row selection, empty state and loading state. All action icons have text/tooltips.
- **Add/Edit product:** XtraForm or DevExpress layout control with grouped fields, live validation, clear size/color and stock variant semantics; action footer always accessible; stock correction not mixed with field edit.
- **Stock intake / sale:** clear selected SKU, old/new count preview, numeric quantity, note, confirmation and success/failure banner; no double-submit.
- **History:** chronological stable audit rows with transaction type badge, exact quantity, before/after, Turkish local timestamp, reversible filter chips; no edit/delete movements.
- **AI guide:** display `Yapay Zeka Rehberi` as tool tab/panel with optional measured inputs, explicit privacy notice, suggested in-stock variants and size uncertainty; loading/cancel/retry. Local inventory always works offline.
- **Reports:** printable, uncluttered grid or ChartControl; XLSX/PDF/CSV export menu, privacy-safe.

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

## 8. Skill usage
This visual contract draws on the **approach** of UI UX Pro Max (design-system reasoning, UX checks, industry color/typography guidance), not on an imported React/web theme. Upstream README: https://github.com/nextlevelbuilder/ui-ux-pro-max-skill. Student may install separately in Codex with the official CLI; do not assert installed unless verified.
