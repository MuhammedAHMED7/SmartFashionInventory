# Repository baseline / audit instructions

> وصف تاريخي لمصدر V2 وتدقيقه. حالة العمل الحالية في [PROGRESS](PROGRESS.md)، والمراحل المقبلة في [PHASES](PHASES.md) مع [خطة PostgreSQL](POSTGRESQL_SETUP.md).
Observed public README and recursive Git tree, main bb6097e11f32d15d1bdbd159f37bfe78ab86c7a7. No full source audit or build performed by plan author. Codex must inspect current local files, not assume remote matches local.

- Root: SmartFashionInventory.slnx, README.md, .gitignore.
- Project: SmartFashionInventory/SmartFashionInventory.csproj, Program.cs, App.config.
- Entities: BaseEntity, IAuditable, Category, Product, Seller, StockMovement.
- Data: AppDbContext, AppDbContextFactory, DatabaseSeeder.
- Repositories: IRepository, Repository.
- Services: IInventoryService, InventoryService, IGeminiGuideService, GeminiGuideService.
- UI: LoginForm, MainForm, GuideForm, MovementHistoryForm, ProductEntryForm, StockOutForm, Form1 (+ Designer/resx).
- Migrations: InitialCreate, TurkishEntityPropertiesAndValidation, AddSellerAndSeed, model snapshot. Check model drift and applied history; do not infer missing migration solely from name.
- Tracked .vs, obj and csproj.user observed. Audit .gitignore; untrack generated files only (git rm --cached with approval); preserve local files. Old `.csproj` references `Npgsql.EntityFrameworkCore.PostgreSQL` (10.0.4), EF Core Design 10.0.16, DevExpress.Win.Design 26.1.*, `net10.0-windows`; README references Neon PostgreSQL and Gemini. Validate compatibility and remove provider dependency only AFTER SQLite conversion tests. Check history for exposed secrets without printing them; if found tell student to rotate/revoke, no history rewrite without separate approval.
- README documents a weak demo credential and a sample connection string with certificate trust enabled. Audit actual implementation; remove unsafe production defaults and document secure local setup. Do not assume actual secret leak.

Phase 00 deliver docs/AUDIT.md with path-by-path KEEP / MODIFY / REMOVE (reason and dependencies) / ADD decisions, actual feature status, dependency versions, schema and migration status, auth/stock/AI risks, build results, proposed phase adjustments. Check Program startup references before removing Form1. Do not delete working forms or rename Turkish entity properties just for style. If requirements conflict with existing data, ask student before implementation.


New v2 approval: migrate to SQLite only after safe data decision, retaining original code and migrations until checks pass. Existing remote main at observed SHA may have advanced; pull safely and inspect current files. Skill repository: https://github.com/nextlevelbuilder/ui-ux-pro-max-skill; upstream README documents `npm install -g ui-ux-pro-max-cli` then `uipro init --ai codex`. As of 2026-12-12 it advertises hundreds of design rules and native Codex CLI support; the skill has NOT been installed on the user's device by this document.
