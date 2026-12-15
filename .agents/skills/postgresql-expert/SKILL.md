---
name: postgresql-expert
description: "Evaluate SmartFashionInventory PostgreSQL, EF Core and Npgsql schema, query plans, integrity, migrations, and recovery."
---

# PostgreSQL

Use the active API EF model and migration history. Compare prerequisites in [PostgreSQL setup](../../../docs/POSTGRESQL_SETUP.md) and [physical keys](../../../docs/diagrams/phase12/POSTGRESQL_KEYS.md). Keep the runtime and migration roles separate. Prefer isolated synthetic PostgreSQL for writes, migrations and concurrency tests.

- Keep stock accounting and document state in atomic transactions with appropriate constraints. Reuse command idempotency and consistent row lock order. Test competing writers on separate connections and confirm business invariants, not just HTTP status. Scope retries to transient failures and preserve idempotency.
- Inspect generated SQL, filter/sort selectivity, row estimates and cardinality. Start with EXPLAIN. EXPLAIN ANALYZE executes the statement, so use a controlled fixture for write queries and sensitive plans. Compare matching data distributions before and after indexes and include write cost.
- Review uniqueness, FK and check constraints, EF migration and compatibility of old data. Separate authorized migration from startup. Verify staging, DBA access, recovery order, and data/constraint parity after restore. Preserve backups, current PostgreSQL volumes, legacy Neon and unrelated projects.

See [PostgreSQL 16 EXPLAIN](https://www.postgresql.org/docs/16/using-explain.html) and [test evidence](../../../docs/TESTING.md) when needed.
