# UI UX Pro Max — verified upstream and Codex integration

## Provenance
Repository: https://github.com/nextlevelbuilder/ui-ux-pro-max-skill
Upstream README: https://github.com/nextlevelbuilder/ui-ux-pro-max-skill/blob/main/README.md
License: MIT (check upstream LICENSE before distributing copies). The public project advertises a CLI compatible with Codex. **This package does not contain or install the upstream third-party skill itself**; it provides verified setup instructions for the student's local Codex environment.

## Install (after Phase 00 audit, during Phase 01)
Open Windows PowerShell at the project root with Node.js/npm installed. Review upstream README and the package before executing.

```powershell
node --version
npm --version
npm install -g ui-ux-pro-max-cli
uipro init --ai codex
```

The npm package is `ui-ux-pro-max-cli` and the installed command is `uipro`; do not use obsolete `uipro-cli`. The skill may create or modify local Codex skill files: inspect `git status --short` and review changes before staging them. Confirm that Codex recognizes the skill before Phase 04. If npm/Internet is unavailable, report NOT INSTALLED; implement from `docs/DESIGN_SYSTEM.md` meanwhile. Do not auto-run untrusted scripts or add generated caches blindly.

## How to use for a Windows desktop app
Ask the skill for design ideas and UX reasoning for *fashion inventory / desktop operations dashboard / Turkish / black crimson brand / DevExpress WinForms / 1366x768*. Use guidance on hierarchy, color contrast, density, navigation, error states, visual rhythm, chart semantics and form behavior. Do NOT select React, Tailwind, web CSS, HTML form components or web-only animations. Apply the guidance with DevExpress WXI skins and actual WinForms controls. `docs/DESIGN_SYSTEM.md` is the binding token contract; proposed changes require student consent.

## Suggested Codex Phase 01 prompt
"Read `docs/SKILL_SETUP.md` and `docs/DESIGN_SYSTEM.md`. Check whether UI UX Pro Max is already installed and available in this Codex workspace; if not, explain official local installation steps, do not run software without my approval. Draft a WinForms/DevExpress-specific visual mapping. Do not redesign forms in Phase 01."
