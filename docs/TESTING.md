# Acceptance test matrix
Use an isolated, disposable file-backed SQLite test DB; never source Neon or live production. Use actual SQLite relational tests, not EF InMemory. Record ID, actual result, PASS/FAIL/NOT RUN, date, commit, environment, evidence and issue. Reset test fixtures safely between cases. Unit tests for validation/calculation; integration tests for real SQLite FK/unique constraints/transactions; UI manual tests on Windows; mock HTTP tests plus real AI smoke. EF InMemory is not proof of relational behavior.

| ID | Phase | Scenario | Expected |
|---|---|---|---|
| T01 | 00–01 | restore/build clean checkout | success or explicit blocker; no hidden errors |
| T02 | 01 | missing DB config; inspect git tracked files | Turkish safe message; no secret/generated files tracked |
| T03 | 02 | fresh DB and upgrade/import from approved isolated PostgreSQL snapshot if necessary | schema matches model; existing records preserved |
| T04 | 02 | seed twice | >=36 SKUs, >=12/category, no duplicates/overwrites, opening movements reconcile |
| T05 | 02–03 | invalid FK, negative stock, duplicate SKU | rejected; no partial writes |
| T06 | 03 | valid/invalid/inactive login; logout | correct access; session cleared; password not logged |
| T07 | 03–04 | create product with stock 10; restart | SKU persists; opening movement +10 |
| T08 | 03–04 | edit name/price; duplicate SKU; blank fields | valid edit persists; invalid rejected; stock unchanged |
| T09 | 03–04 | delete unused zero-stock SKU; archive historical SKU | delete works; archive retains history; no cascade |
| T10 | 03–04 | add 5 to stock 10; sell 3 | stock 12; two movements with seller and before/after |
| T11 | 03–04 | sell 13 from stock 12; quantity 0/-1/fraction | reject; stock/history unchanged |
| T12 | 03–04 | sell exact 12; cancel another dialog | zero stock; cancel no writes |
| T13 | 03 | simulate movement insert failure | stock rollback |
| T14 | 03 | two concurrent sales of 7 from stock 10 | only one succeeds; stock 3; one movement |
| T15 | 04 | combined category/brand/size/color/SKU filters | correct intersection; reset restores list |
| T16 | 04 | stock equals threshold; zero stock | critical filter includes both; zero distinguishable |
| T17 | 04 | 1366x768, 1920x1080, 125% DPI, tab navigation | no inaccessible controls; clear focus |
| T18 | 05 | history filter by dates/type/seller; archived SKU | correct immutable history and local time |
| T19 | 05 | dashboard after stock update | counts/units match database |
| T20 | 05 | export filtered rows to XLSX/CSV/PDF | files open, correct rows/headers/Turkish characters |
| T21 | 05 | cancel/locked path/empty export; formula-like text | safe handling; no executable CSV formula |
| T22 | 06 | valid guide with in-stock candidates | approximate size and real SKU only; no stock change |
| T23 | 06 | invalid measurements/no candidates | validation or no-match message; no needless API call |
| T24 | 06 | mock invented SKU/malformed JSON | reject invalid output; no fake recommendation |
| T25 | 06 | missing key/401/429/timeout/offline/cancel | clear error; UI responsive; inventory remains usable |
| T26 | 06 | actual Gemini request with synthetic inputs | real successful response verified against inventory |
| T27 | 07 | restart, repeated operations, DB outage | persistence; safe errors; no duplicate submissions |
| T28 | 08 | clean offline-first SQLite setup following README; live demo | student can reproduce and explain all core flows |

Suggested commands: `dotnet restore SmartFashionInventory.slnx`, `dotnet build SmartFashionInventory.slnx`, `dotnet test SmartFashionInventory.slnx` (after test project is included), `dotnet run --project SmartFashionInventory/SmartFashionInventory.csproj` on Windows after safe DB configuration. Verify EF tool version before `dotnet ef migrations list --project SmartFashionInventory/SmartFashionInventory.csproj --startup-project SmartFashionInventory/SmartFashionInventory.csproj`; never apply migration blindly. Record manual tests separately; successful compilation is not a UI test.


## Additional v2 tests (29–38)
| ID | Phase | Scenario | Expected |
|---|---|---|---|
| T29 | 01 | Verify Codex skill presence and CLI version | Skill is loaded and verified, or clearly NOT INSTALLED; no false claim |
| T30 | 02 | Open fresh SQLite database offline, restart | DB persists at stable app-data path with data intact |
| T31 | 02 | PRAGMA foreign_keys and CHECK/UNIQUE constraints | Invalid FK, duplicate SKU and negative stock blocked in real SQLite |
| T32 | 02 | Legacy PostgreSQL data audit on an approved copy | counts, IDs, money, dates, history and totals match after import; originals unchanged |
| T33 | 02 | Backup and restore after stock movement | restored file is consistent; no missing journal/WAL transactions |
| T34 | 03 | Two independent SQLite connections perform simultaneous outflows | no oversell; precisely one successful write/movement |
| T35 | 04 | Crimson Noir text and button contrast, keyboard focus | >=4.5:1 regular text, distinct focus/danger status, readable disabled state |
| T36 | 04 | Resizing and Windows DPI 100,125,150% | sidebar, table, dialogs and error messages remain usable |
| T37 | 05 | Chart labels, category counts, charts after updates | actual DB values; no fabricated revenue trend |
| T38 | 06–08 | Internet disconnected with AI key configured | inventory fully usable, AI shows safe connection error only |
