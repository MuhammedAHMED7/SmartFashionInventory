---
name: code-review
description: "Review SmartFashionInventory diffs and directly affected consumers for regressions, security, maintainability, and API compatibility."
---

# Code review

- Establish the comparison base and inspect staged, unstaged and new files. Follow changed code to direct callers, shared contracts and persistence boundaries. Expand reading only when an observed dependency needs it.
- Review correct outcomes and behavior on null, cancellation, partial failure and retries. Check ownership/disposal, races, deadlocks, transaction integrity, API contract compatibility, role/location enforcement, migration compatibility, duplication and newly unreachable code where relevant. Review licenses, secrets and local artifacts for any outgoing change.
- Lead with findings by impact, give a file and line, an affected caller or scenario, and the evidence. Distinguish confirmed faults from gaps in coverage. For a review-only request, keep changes out of scope. Record review scope and relevant checks when no findings remain.

Use [selective testing](../smartfashion-selective-testing/SKILL.md) when verification is needed and [security](../application-security/SKILL.md) for material security changes.
