"""One-time, insert-only university collection for the inspected local Fashion catalog.

Use the dedicated -Fashion fixture, never a working store as the source. PostgreSQL
enforces all movement/document constraints. No session, authority or existing
credential is transferred. Rehearse on a restored local copy before applying.
"""
import argparse
import hashlib
import re
import subprocess
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument("tag")
parser.add_argument("--apply", action="store_true")
parser.add_argument("--protected-backup", type=Path)
parser.add_argument("--verified-sha256")
args = parser.parse_args()
if not re.fullmatch("[0-9a-f]{10}", args.tag):
    raise SystemExit("Invalid fixture tag")
src = "sfi-v3-academic-" + args.tag
source = "sfi_v3_test_academic_" + args.tag
dest = "sfi_v3_dev_local" if args.apply else "sfi_v3_test_fashion_4176"


def docker(*cmd, data=None):
    result = subprocess.run(["docker", "--context", "desktop-linux", *cmd], input=data, capture_output=True)
    if result.returncode:
        # Never echo rows, credential material or connection details.
        diagnostic = result.stderr.decode(errors="replace")
        codes = re.findall(r"(?:ERROR|FATAL):\s+([0-9A-Z]{5}):", diagnostic)
        tables = re.findall(r'(?:constraint|relation|column|table|sequence) "([A-Za-z_0-9]+)"', diagnostic)
        raise SystemExit(f"Database operation refused: {codes} {tables}")
    return result.stdout.strip(b"\r\n")


def query(sql, staging=False):
    return docker("exec", src if staging else "sfi-v3-dev", "psql", "-XAt", "-v", "VERBOSITY=verbose",
                  "-U", "postgres", "-d", source if staging else dest, "-c", sql)


if docker("inspect", "--format", '{{index .Config.Labels "sfi.academic.demo"}}', src).decode() != args.tag:
    raise SystemExit("Unexpected source")
if docker("inspect", "--format", "{{range .Mounts}}{{.Name}}{{end}}", "sfi-v3-dev") != b"sfi-v3-dev-data":
    raise SystemExit("Unexpected storage")
if query("""SELECT count(*) FROM sfi_v3."AuditLogs" WHERE "Action"='fashion-sample-v1'""") != b"0":
    print("Already imported. No changes.")
    raise SystemExit()
if query("""SELECT count(*) FROM sfi_v3."Products" WHERE "Sku" LIKE 'AKD-%'""", True) != b"144":
    raise SystemExit("Unverified collection")
if args.apply and (not args.protected_backup or args.protected_backup.suffix != ".dpapi"
                   or args.protected_backup.stat().st_size < 1024):
    raise SystemExit("Protected backup required")
if args.apply:
    if hashlib.sha256(args.protected_backup.read_bytes()).hexdigest() != (args.verified_sha256 or "").lower():
        raise SystemExit("Protected copy does not match the verified backup")
    if docker("exec", "sfi-v3-dev", "psql", "-XAt", "-U", "postgres", "-d", "sfi_v3_test_fashion_4176",
              "-c", """SELECT count(*) FROM sfi_v3."AuditLogs" WHERE "Action"='fashion-sample-v1'""") != b"1":
        raise SystemExit("Restore and rehearse first")
    if query("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid() AND backend_type='client backend'") != b"0":
        raise SystemExit("Close the local API and other sessions first")
print("Fashion academic batch: 144 SKUs, 100 sales, 10 queued, 30 returns, 30 requests, 20 shipments, "
      "8 suppliers, 15 orders, 10 receipts, 5 applications. Existing photos take priority.")

parts = []


def emit(sql):
    parts.append(sql.encode() + b"\n")


emit("""
BEGIN;
SET LOCAL lock_timeout='5s';
SET LOCAL search_path=sfi_v3,pg_catalog;
SELECT pg_advisory_xact_lock(4176001);
LOCK TABLE "Products","ProductImages","InventoryStocks","Users","SaleOrders" IN SHARE ROW EXCLUSIVE MODE;
DO $$ BEGIN
 IF EXISTS (SELECT FROM "AuditLogs" WHERE "Action"='fashion-sample-v1')
 OR NOT EXISTS (SELECT FROM "StoreSettings" WHERE lower("Name")='fashion')
 OR (SELECT count(*) FROM "Users" WHERE "RoleId"=1)<>1
 OR (SELECT count(*) FROM "Products")<>36
 OR (SELECT count(*) FROM "Users")<>3
 OR (SELECT count(*) FROM "SaleOrders")<>1
 OR (SELECT count(*) FROM "ProductImages")<>4
 OR (SELECT sum("OnHand") FROM "InventoryStocks")<>936
 OR (SELECT count(*) FROM "Products" WHERE "StyleCode" LIKE 'DEMO-%')<>36
 OR (SELECT count(*) FROM "RegisterSales")<>0
 OR (SELECT count(*) FROM "PurchaseOrders")<>0
 OR (SELECT count(*) FROM "InventoryLocations" WHERE ("Id","Code") IN
 ((1,'MERKEZ'),(2,'E-REYON'),(3,'K-REYON'),(4,'C-REYON')))<>4
 OR (SELECT count(*) FROM "Categories" WHERE ("Id","Name") IN ((1,'Erkek'),(2,'Kadın'),(3,'Çocuk')))<>3
 THEN RAISE EXCEPTION 'Unrecognized baseline'; END IF;
END $$;
CREATE TEMP TABLE old_photos AS SELECT * FROM "ProductImages";
CREATE TEMP TABLE old_stock AS SELECT * FROM "InventoryStocks";
""")
tables = """Users EmployeeRequests Products InventoryStocks StockMovements Suppliers PurchaseOrders PurchaseOrderLines
PurchaseReceipts PurchaseReceiptLines PurchaseEvents StockRequests StockRequestLines StockTransfers StockTransferLines
StockRequestEvents SaleOrders SaleOrderLines RegisterSales RegisterSaleLines SaleSlips SaleRefunds SaleRefundLines
SalesEvents AuditLogs""".split()
for table in tables:
    quoted = f'"{table}"'
    columns = query(f"""SELECT string_agg(quote_ident(column_name),',' ORDER BY ordinal_position)
        FROM information_schema.columns WHERE table_schema='sfi_v3' AND table_name='{table}'
        AND column_name NOT IN ('RecordedTransaction','PasswordHash','SecurityStamp')""", True).decode()
    if not re.fullmatch(r'["A-Za-z,0-9_]+', columns):
        raise SystemExit("Unexpected columns")
    stage = "tmp_" + table.lower()
    where = ""
    if table == "AuditLogs":
        where = """ WHERE "Action" NOT LIKE 'catalog-%' AND "Action" NOT IN ('logout','management-login','personnel-login',
            'manager-established-by-operator','showcase-complete')"""
    rows = query(f'COPY (SELECT {columns} FROM sfi_v3.{quoted}{where}) TO STDOUT', True)
    emit(f'CREATE TEMP TABLE {stage} AS SELECT {columns} FROM {quoted} WITH NO DATA;')
    emit(f'COPY {stage} FROM STDIN;')
    if rows:
        parts.append(rows + b"\n")
    emit(r"\.")
    if table == "Users":
        # Keep all synthetic operators disabled. No real manager is attributed simulated decisions.
        emit("""UPDATE tmp_users SET "DisplayName"='Akademi '||"DisplayName",
          "Status"=CASE WHEN "Status"=1 THEN 2 ELSE "Status" END,
          "RoleId"=CASE WHEN "RoleId"=1 THEN NULL ELSE "RoleId" END;""")
        emit(f"""INSERT INTO "Users" ({columns},"PasswordHash","SecurityStamp")
              SELECT {columns},'AA==',gen_random_uuid() FROM tmp_users;""")
    elif table == "Products":
        emit("""UPDATE tmp_products t SET
           "BrandOptionId"=(SELECT "Id" FROM "CatalogValues" WHERE "Kind"=1 AND "Name"=t."Brand"),
           "SizeOptionId"=(SELECT "Id" FROM "CatalogValues" WHERE "Kind"=2 AND "Name"=t."Size"),
           "ColorOptionId"=(SELECT "Id" FROM "CatalogValues" WHERE "Kind"=3 AND "Name"=t."Color");""")
    elif table == "InventoryStocks":
        emit("""INSERT INTO "InventoryStocks" ("ProductId","LocationId","OnHand","Reserved","LowStockThreshold")
          SELECT "ProductId","LocationId",0,0,"LowStockThreshold" FROM tmp_inventorystocks;""")
    elif table == "Suppliers":
        emit("""UPDATE tmp_suppliers SET "Note"='Akademik örnek';""")
    if table not in ("Users", "InventoryStocks"):
        emit(f"INSERT INTO {quoted} ({columns}) SELECT {columns} FROM {stage};")
    if table == "StockMovements":
        emit("""DO $$ DECLARE m record; BEGIN
          FOR m IN SELECT * FROM tmp_stockmovements ORDER BY "Id" LOOP
           UPDATE "InventoryStocks" SET "OnHand"=m."After" WHERE "ProductId"=m."ProductId"
             AND "LocationId"=m."LocationId" AND "OnHand"=m."Before" AND m."Before"+m."Delta"=m."After";
           IF NOT FOUND THEN RAISE EXCEPTION 'Broken ledger'; END IF;
          END LOOP;
          UPDATE "InventoryStocks" b SET "Reserved"=s."Reserved" FROM tmp_inventorystocks s
            WHERE b."ProductId"=s."ProductId" AND b."LocationId"=s."LocationId";
        END $$;""")
    if '"Id"' in columns:
        emit(f"""DO $$ DECLARE seq text; nextid bigint; BEGIN
            seq := pg_get_serial_sequence('sfi_v3.{quoted}', 'Id');
            IF seq IS NOT NULL THEN
              SELECT greatest(max("Id")+1,pg_sequence_last_value(seq::regclass)+1) INTO nextid FROM {quoted};
              EXECUTE format('ALTER SEQUENCE %s RESTART WITH %s',seq,nextid);
            END IF;
            END $$;""")

emit('CREATE TEMP TABLE photos (style text PRIMARY KEY, png bytea);')
emit('COPY photos FROM STDIN;')
parts.append(query("""COPY (SELECT DISTINCT ON (p."StyleCode") p."StyleCode", i."Png"
    FROM sfi_v3."ProductImages" i JOIN sfi_v3."Products" p ON p."Id"=i."ProductId"
    ORDER BY p."StyleCode",p."Id") TO STDOUT""", True) + b"\n")
emit(r"\.")
emit("""
INSERT INTO "ProductImages" ("ProductId","Png")
SELECT "Id",png FROM "Products" JOIN photos ON style="StyleCode";
WITH existing AS (
 SELECT p.*,row_number() over(partition by "CategoryId","ProductType","Color" ORDER BY "Id") AS n
 FROM "Products" p WHERE "StyleCode" LIKE 'DEMO-%'
), candidates AS (
 SELECT p.*,row_number() over(partition by "CategoryId","ProductType","Color" ORDER BY "StyleCode") AS n
 FROM (SELECT DISTINCT "CategoryId","ProductType","Color","StyleCode" FROM tmp_products) p
)
INSERT INTO "ProductImages" ("ProductId","Png")
SELECT e."Id", f.png FROM existing e JOIN candidates c USING ("CategoryId","ProductType","Color",n)
JOIN photos f ON f.style=c."StyleCode" ON CONFLICT DO NOTHING;
DO $$ BEGIN
 IF EXISTS (SELECT * FROM old_stock EXCEPT SELECT * FROM "InventoryStocks")
 OR EXISTS (SELECT * FROM old_photos EXCEPT SELECT * FROM "ProductImages")
 OR EXISTS (SELECT * FROM tmp_inventorystocks EXCEPT SELECT * FROM "InventoryStocks")
 OR (SELECT count(*) FROM "ProductImages")<>180
 OR (SELECT count(*) FROM "RegisterSales")<>100
 OR (SELECT count(*) FROM "SaleRefunds")<>30
 OR (SELECT count(*) FROM "StockRequests")<>30
 OR (SELECT count(*) FROM "PurchaseReceipts")<>10
 OR (SELECT count(*) FROM "Users" WHERE "RoleId"=1)<>1
 THEN RAISE EXCEPTION 'Reconciliation failed'; END IF;
END $$;
INSERT INTO "AuditLogs" ("Action","Reference","OccurredAt") VALUES ('fashion-sample-v1','AKD · Akademik örnek',now());
SET CONSTRAINTS ALL IMMEDIATE;
GRANT UPDATE ("PurchasePriceKurus") ON "Products" TO sfi_v3_runtime;
GRANT DELETE ON "Products","ProductImages" TO sfi_v3_runtime;
COMMIT;
""")
docker("exec", "-i", "sfi-v3-dev", "psql", "-Xq", "-v", "ON_ERROR_STOP=1", "-v",
       "VERBOSITY=verbose", "-U", "postgres", "-d", dest, data=b"".join(parts))
print("Committed and reconciled", dest)
