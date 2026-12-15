---
name: gemini-ai-engineering
description: "Design or review SmartFashionInventory's server-side Gemini provider, grounded role-scoped analysis, schema validation, and usage limits."
---

# Gemini engineering

Keep the implemented size guide as the baseline. Use the server provider boundary under `SmartFashionInventory.Api/Assistant` and the [Phase 10 evidence](../../../docs/PHASE_10_REPORT.md). Apply the role cases below only to approved extensions.

| Role | Authorized advisory focus |
|---|---|
| Mağaza Yöneticisi | Store sales, stock, purchases and returns |
| Yönetici Yardımcısı | Requests and reviews within delegated authority |
| Reyon Sorumlusu | Assigned section, shortages and slow-moving items |
| Satıcı (proposed display name Satış Danışmanı) | Sizing, product, color and in-stock alternatives |
| Kasiyer | In-scope sales, receipts and returns |
| Depo Sorumlusu | Warehouse balances, surpluses, shortages, shipments and reservations |
| Satın Alma Görevlisi | Supplier, cost and replenishment analysis |

- Apply session, role, delegation and location checks before retrieval. Compute totals in authorized PostgreSQL queries through services. Pass small, data-minimized factual aggregates, time windows and candidate IDs. Keep free-form customer/user text, secrets and sensitive information out of prompts when not needed.
- Treat prompts, catalog text and provider output as untrusted. Use structured JSON Schema and validate syntax, semantics, allowed IDs, availability and citations against the scoped data. Report missing evidence and let local records supply numbers. Keep reports and recommendations advisory. Any approved function calls go through allowlisted read-only server functions with server authorization. The model cannot run SQL or commit finance, inventory or permission changes.
- Set request and output budgets, per-user/global limits, cancellation and timeouts. Bound retries, reuse safe scoped work and present a local fallback. Use sanitized metrics for latency, token use and failures. Verify contract behavior locally with synthetic data, and distinguish a permitted live provider test from simulation.
- Keep API keys server-only and verify current model/schema capabilities on demand. Paid services and live calls obey the project authorization and available quotas.

See [Gemini structured outputs](https://aistudio.google.com/docs/structured-output) and [local configuration](../../../docs/GEMINI_SETUP_TR_AR.md).
