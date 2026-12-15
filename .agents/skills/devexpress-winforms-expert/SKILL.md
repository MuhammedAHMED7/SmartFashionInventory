---
name: devexpress-winforms-expert
description: "Design or review SmartFashionInventory DevExpress WinForms forms, controls, accessibility, DPI behavior, and designer-safe UI."
---

# DevExpress WinForms

- Reuse the existing `Presentation` theme/layout helpers and role shell. For authorized work, evaluate XtraForm for windows and FluentDesignForm, AccordionControl or NavigationFrame for shell changes. Compare each to the existing shell before changing focus, authorization-driven visibility or selection. Treat splash as a startup presentation for actual readiness, with bounded wait and recoverable failure.
- Keep partial classes, Designer-serialized properties and `.resx` intact. Constructors must load in Designer without API, login, files or background work. Bind data and start cancellable work at runtime. Surface actionable Turkish messages and send sanitized technical diagnostics to the appropriate operator log.
- Choose GridControl + GridView for dense work. Use TileView when imagery helps and ChartControl for trends. Preserve selection, sort and filtering when refreshing server-paged data. Reuse SVG resources and accessible names for icon-only actions.
- Keep per-monitor DPI behavior aligned with the current project and anchor/dock/table layouts. Check small window sizes, monitor scaling, Turkish text length, tab order, focus/re-entry, menu keyboard navigation and both themes when the change affects them.
- Cancel callbacks and detach subscriptions at disposal. Track ownership of image/font/icon objects and dispose only owned resources. Marshal updates onto the UI thread and avoid applying stale results after navigation or close.

Use [DevExpress DPI documentation](https://docs.devexpress.com/WindowsForms/116666/common-features/high-dpi-support) for version-specific behavior and the [design system](../../../docs/DESIGN_SYSTEM.md) for current tokens.
