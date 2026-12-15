---
name: performance-optimization
description: "Measure and improve SmartFashionInventory startup, WinForms responsiveness, API latency, database queries, images, CPU, or memory."
---

# Performance

- Capture a reproducible baseline with startup-to-ready time or an explicit request percentile, sample count, dataset size, parallelism, environment and cold/warm state. Reuse relevant [Phase 11 measurements](../../../docs/PHASE_11_REPORT.md). Observe bounded CPU/memory and the UI thread when material to the issue.
- Identify which layer dominates from traces or metrics. Use server-side paging, projection and indexes when verified. Search affected user flows for N+1 requests and compare allocations, round trips and database work. For views with images, bound cache and thumbnail sizes, honor cancellations, discard stale results and dispose owned resources.
- Keep the UI responsive by moving blocking work off its thread, with cancellable operations and safe UI updates. Check correct loading/empty/error behavior and authorization after optimizations.
- Change the measured bottleneck incrementally. Repeat with comparable inputs and report baseline, revised values, effect on correctness and known limits. If measurement is unavailable, distinguish a hypothesis from an improvement.

Use [PostgreSQL plans](../postgresql-expert/SKILL.md) or [WinForms performance and DPI](../devexpress-winforms-expert/SKILL.md) only for the affected layer.
