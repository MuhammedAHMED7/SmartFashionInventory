---
name: dotnet-architecture
description: "Change or review SmartFashionInventory C#/.NET 10 service boundaries, ASP.NET Core API contracts, async behavior, and incremental refactoring."
---

# .NET architecture

Read the relevant path through [architecture](../../../docs/ARCHITECTURE.md) and [API contracts](../../../docs/API_DESIGN.md). Preserve WinForms to Contracts, API to Core/Contracts, and Tests through supported entry points. Core owns domain rules, API composes auth, services and infrastructure, and WinForms handles presentation and request coordination.

- Apply SOLID where it makes a concrete boundary clearer. Reuse domain methods and injection in ApiHost. Choose DI lifetime according to scope, especially scoped DbContext and any background hosted worker. Add interfaces where implementations or ownership vary.
- Keep DTOs independent of EF entities. Review serialization defaults, validation, nullability, paging, timestamps, money and error mappings against current callers. Preserve existing wire semantics and concurrency tokens unless the task explicitly changes the contract.
- Pass cancellation from the user action or request through HTTP, services, and data access. Treat cancellation distinctly from business failure. Bound remote calls and ensure retries cannot duplicate committed mutations.
- Refactor through existing entry points in small slices. Follow a change from UI to business rule and persistence, cover the affected cross-project seams, and document a compatibility or rollback decision only when necessary.

Consult [Microsoft .NET architecture guidance](https://learn.microsoft.com/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures) for trade-offs.
