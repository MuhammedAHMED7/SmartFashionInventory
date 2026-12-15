---
name: smartfashion-brand-design
description: "Specify SmartFashionInventory Crimson Noir Cream theme experiments, design tokens, and accessible DevExpress component states."
---

# Crimson Noir Cream

The proposed palette is an experiment for an approved design task. Current Phase 09 implementation follows the [design system](../../../docs/DESIGN_SYSTEM.md). Consult UI/UX Pro Max for targeted design reasoning and use the DevExpress skill for control behavior.

| Trial token | Value | Candidate use |
|---|---|---|
| Luxury Black | #111111 | Dark canvas |
| Rich Black | #1C1C1E | Dark surfaces |
| Crimson Red | #B91C35 | Primary light-theme action |
| Deep Red | #80152A | Pressed action on light surfaces |
| Warm Cream | #F5F0E8 | Light canvas |
| Ivory | #FFF9F0 | Light surfaces |
| Soft Beige | #E8DECF | Separators or tertiary surfaces |
| Champagne Gold | #C6A477 | Accent on dark surfaces after contrast check |
| Charcoal Text | #24211F | Main light-theme text |

Define semantic tokens for text, surfaces, focus, borders, primary action and severity separately in each theme. Check actual state combinations, including disabled, selected and focused rows. Aim for 4.5:1 normal text, 3:1 large text and 3:1 for meaningful controls and focus indicators where applicable. Pair status color with icon and label. Keep brand crimson distinct from destructive actions.

Set shared typography, spacing, icons and density for Turkish labels. Apply consistently to buttons, cards, forms, tables and charts, including loading, empty, error and success states. Mock the affected surface in both themes and compare actual WinForms rendering when implementation is authorized. Keep theme tokens and store branding centrally editable.
