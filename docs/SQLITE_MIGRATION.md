# PostgreSQL -> SQLite transition: safe execution plan

## Context / approved scope
The remote project currently uses .NET 10, EF Core, Npgsql and Neon PostgreSQL. The user prefers local SQLite for a reliable offline classroom demo. **Provider change is approved in principle; live data loss or destructive conversion is NOT approved.** Phase 00 is read-only; Phase 02 implements SQLite after Phase 01 plan review.

## Phase 00 — source audit (no writes)
1. Inventory all Npgsql settings in `csproj`, `AppDbContext`, design-time factory, seeder, README, migrations, tools and environment variables. Verify which settings are ignored; no secret disclosure.
2. Determine if Neon contains only disposable demo data or valuable records. Never assume blank or safe. Record category/product/seller/movement field mappings, PK/FK, checks, indexes, constraints, enum, decimal and timestamp handling.
3. Inspect original migrations; ensure none are mistakenly applied to SQLite. Identify any historical field mismatch/seed expectations. Check permission and resource costs.
4. Produce `docs/AUDIT.md` and proposed reconciliation/rollback plan; stop.

## Phase 01 — preparations
1. Agree on persistent user-specific path `LocalApplicationData/SmartFashionInventory/inventory.db`, optional test path override. Create a strategy for secrets separate from DB.
2. Establish safe PostgreSQL backup/export method without embedding credentials; if source has real data, student performs/approves backup. Include exact counts/checksum of record IDs, movement sums and variant stock.
3. Establish a file-backed disposable SQLite integration-test DB, SQLite backup API, and restore rehearsal.
4. Confirm DevExpress/.NET/SQLite provider compatibility before modifications.

## Phase 02 — implementation only after gate
1. Replace `Npgsql.EntityFrameworkCore.PostgreSQL` with a compatible verified `Microsoft.EntityFrameworkCore.Sqlite` package. Update DbContext configuration and design-time factory using a single path resolver. Update `.gitignore` for SQLite DB / WAL / SHM. Do not commit existing settings/secret files.
2. Keep historical PG migrations unchanged and separate from the new SQLite migration chain in provider-specific location or archived documentation. For SQLite generate a verified baseline migration, do not run `dotnet ef database update` against an unspecified path.
3. Implement actual constraints/FKs, schema mapping and idempotent seeds. Decimal money needs tested precise conversion (prefer integer cents), UTC timestamps and Turkish search normalization need explicit roundtrip tests.
4. If an approved source export exists, map and import records into NEW SQLite file in a transaction; preserve IDs, seller references and history. Do not fabricate legacy past movements. Detect opening balances if needed.
5. Verify counts, money totals, stock totals and movement ledger against approved source; use read-only before/after report. Rerun all CRUD and stock tests on SQLite.
6. Demonstrate actual app restart, offline use, safe backup and restoration. Report source Neon DB was NOT deleted; request later separate approval before any retirement.

## Safety invariants
- No drop/create/reset/overwrite of actual Neon data. No unapproved automatic migration of existing source. No reuse of PostgreSQL SQL migration against SQLite.
- SQLite file is stored outside repository and build output; use `PRAGMA foreign_keys=ON`, defined busy timeout and atomic transactions. Independent connection concurrency test: two withdrawals cannot oversell.
- Stable file path is displayed/documented for backups. Do not copy open WAL files as a backup mechanism. Handle disk full, locked file and permission denial.
- Missing AI key or offline Gemini must not disable catalog and stock features.
- Phase 02 gate includes restoring from backup and matching original counts/sums on approved data snapshot, if available.
