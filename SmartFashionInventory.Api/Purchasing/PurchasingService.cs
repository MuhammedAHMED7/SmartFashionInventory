using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Purchasing;

internal sealed partial class PurchasingService(InventoryDbContext db, StaffIdentity identity, TimeProvider clock)
{
    private const int PageSize = 25;
    private DateTimeOffset Now => clock.GetUtcNow();

    internal async Task<PurchaseOptions> OptionsAsync(string hash, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandPurchaseUser(actor);
        return new PurchaseOptions(actor.Profile.Locations.Where(x => x.Kind == (int)LocationKind.Warehouse &&
            (actor.IsOwner || PurchaseSites(actor).Contains(x.Id))).ToArray());
    }

    internal async Task<PurchaseProduct[]> ProductsAsync(string hash, string? q, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandBuyer(actor);
        var search = Text(q, 80);
        if (search is null || search.Length < 2) return [];
        var key = CatalogText.Key(search);
        var code = search.ToUpperInvariant();
        return await db.Products.AsNoTracking().Where(p => p.IsActive &&
                (p.Sku.Contains(code) || p.NameKey.Contains(key) || p.Barcode != null && p.Barcode.Contains(code)))
            .OrderBy(p => p.NameKey).ThenBy(p => p.Id).Take(30)
            .Select(p => new PurchaseProduct(p.Id, p.Sku, p.Name)).ToArrayAsync(stop);
    }

    internal async Task<PageResult<PurchaseOrderRow>> ListAsync(string hash, PurchaseQuery query, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandPurchaseUser(actor);
        var candidates = Visible(actor, db.Set<PurchaseOrder>().AsNoTracking());
        if (query.WarehouseId is int site)
        {
            if (!PurchaseSites(actor).Contains(site)) throw StaffFailure.Denied();
            candidates = candidates.Where(o => o.WarehouseId == site);
        }
        if (query.SupplierId is int supplier) candidates = candidates.Where(o => o.SupplierId == supplier);
        if (query.Status is { } status) candidates = candidates.Where(o => o.Status == (PurchaseState)status);
        if (query.Deliveries == true) candidates = candidates.Where(o => o.Status == PurchaseState.Ordered || o.Status == PurchaseState.PartlyReceived);
        if (query.Received == true) candidates = candidates.Where(o => o.Lines.Any(l => l.Received > 0));
        if (Text(query.Q, 80) is { } term)
        {
            var key = CatalogText.Key(term);
            var code = term.ToUpperInvariant();
            candidates = candidates.Where(o => o.Number.Contains(code) || o.Supplier.CompanyKey.Contains(key) ||
                o.Lines.Any(l => l.Product.Sku.Contains(code)));
        }

        var page = Page(query.Page);
        var total = await candidates.CountAsync(stop);
        var desc = query.Desc ?? true;
        var ordered = query.Sort switch
        {
            "number" => Ordered(candidates, o => o.Number, desc),
            "supplier" => Ordered(candidates, o => o.Supplier.CompanyKey, desc),
            "total" => Ordered(candidates, o => o.Lines.Sum(l => l.Requested * l.UnitCostKurus), desc),
            _ => Ordered(candidates, o => o.OrderDate, desc)
        };
        var rows = await ordered.ThenByDescending(o => o.Id).Skip((page - 1) * PageSize).Take(PageSize)
            .Select(Row).ToArrayAsync(stop);
        return new PageResult<PurchaseOrderRow>(rows, total, page, PageSize);
    }

    internal async Task<PurchaseOrderDetail> DetailAsync(string hash, int id, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var order = await FindAsync(actor, id, stop);
        var row = await db.Set<PurchaseOrder>().AsNoTracking().Where(o => o.Id == id).Select(Row).SingleAsync(stop);
        var employees = await db.Set<User>().AsNoTracking().Where(x => x.Id == order.CreatedBy || x.Id == order.ApprovedBy)
            .ToDictionaryAsync(x => x.Id, x => x.DisplayName, stop);
        var items = await db.Set<PurchaseOrderLine>().AsNoTracking().Where(x => x.OrderId == id).OrderBy(x => x.Product.Sku)
            .Select(x => new PurchaseOrderItem(x.ProductId, x.Product.Sku, x.Product.Name, x.Requested, x.Approved, x.Received,
                x.Cancelled, x.Approved - x.Received - x.Cancelled, x.UnitCostKurus, x.Requested * x.UnitCostKurus,
                x.Approved * x.UnitCostKurus)).ToArrayAsync(stop);
        var receipts = await (from receipt in db.Set<PurchaseReceipt>().AsNoTracking()
                              join user in db.Set<User>() on receipt.ReceivedBy equals user.Id
                              where receipt.OrderId == id
                              orderby receipt.Id
                              select new PurchaseReceiptRow(receipt.Id, receipt.Document, user.DisplayName, receipt.ReceivedAt, receipt.Note,
                                  receipt.Lines.Sum(l => l.Quantity * l.UnitCostKurus),
                                  (from l in receipt.Lines
                                   join orderLine in db.Set<PurchaseOrderLine>() on l.OrderLineId equals orderLine.Id
                                   orderby orderLine.Product.Sku
                                   select new PurchaseReceiptItem(orderLine.ProductId, orderLine.Product.Sku, l.Quantity,
                                       l.UnitCostKurus, l.MovementId, db.Movements.Where(m => m.OriginalMovementId == l.MovementId)
                                           .Select(m => (int?)m.Id).FirstOrDefault())).ToArray())).ToArrayAsync(stop);
        var events = await (from op in db.Set<PurchaseEvent>().AsNoTracking()
                            join user in db.Set<User>() on op.ActorId equals user.Id
                            where op.OrderId == id
                            orderby op.Id
                            select new { op.Action, op.Status, user.DisplayName, op.At, op.Note, op.RecommendedApproval, op.Document, op.Differences })
            .ToArrayAsync(stop);
        var history = events.Select(x => new PurchaseHistory((PurchaseAction)x.Action, (PurchaseStatus)x.Status, x.DisplayName, x.At,
            x.Note, x.RecommendedApproval, x.Document,
            x.Differences is null ? [] : JsonSerializer.Deserialize<PurchaseQuantity[]>(x.Differences) ?? [])).ToArray();
        return new PurchaseOrderDetail(row, order.Version, employees[order.CreatedBy], order.ApprovedBy is int manager ? employees[manager] : null,
            order.CreatedAt, order.UpdatedAt, order.Note, items, receipts, history, Actions(actor, order));
    }

    internal Task<PurchaseResult> SaveDraftAsync(string hash, Guid key, int? id, SavePurchaseOrder input, CancellationToken stop)
    {
        var items = DraftLines(input.Lines);
        var note = Text(input.Note, 500);
        if (input.OrderDate == default || input.ExpectedDate < input.OrderDate)
            throw StaffFailure.Invalid("Sipariş ve tahmini teslim tarihleri geçersiz.");
        var fingerprint = Fingerprint(input with { Lines = items, Note = note }, id, id.HasValue ? PurchaseAction.Edit : PurchaseAction.Create);
        return WriteAsync(hash, async actor =>
        {
            DemandBuyer(actor);
            if (!At(actor, PurchasePermissions.Manage, input.WarehouseId)) throw StaffFailure.Denied();
            var order = id is int orderId ? await FindAsync(actor, orderId, stop) : null;
            if (order is not null && !CanAct(actor, order, PurchaseAction.Edit)) throw StaffFailure.Denied();
            if (await AlreadyAsync(actor, key, fingerprint, stop) is { } existing) return existing;
            if (order is not null)
            {
                DemandAction(actor, order, PurchaseAction.Edit, input.ExpectedVersion);
            }
            else if (input.ExpectedVersion.HasValue)
            {
                throw StaffFailure.Invalid("Yeni sipariş için sürüm girilmez.");
            }

            await DemandActiveSupplierAsync(input.SupplierId, stop);
            if (!await db.Set<InventoryLocation>().AnyAsync(x => x.Id == input.WarehouseId && x.Kind == LocationKind.Warehouse, stop))
                throw StaffFailure.Invalid("Teslimat konumu bir depo olmalıdır.");
            var ids = items.Select(l => l.ProductId).ToArray();
            if (await db.Products.CountAsync(p => ids.Contains(p.Id) && p.IsActive, stop) != ids.Length)
                throw StaffFailure.Invalid("Yalnızca etkin ürünler sipariş edilebilir.");

            var create = order is null;
            order ??= new PurchaseOrder { Number = "SA-" + Guid.NewGuid().ToString("N").ToUpperInvariant(), CreatedBy = actor.User.Id, CreatedAt = Now };
            order.SetDraft(input.SupplierId, input.WarehouseId, input.OrderDate, input.ExpectedDate, note);
            var removed = order.Lines.Where(x => !ids.Contains(x.ProductId)).ToArray();
            foreach (var line in removed)
            {
                order.Lines.Remove(line);
                db.Remove(line);
            }
            foreach (var item in items)
            {
                var line = order.Lines.SingleOrDefault(x => x.ProductId == item.ProductId);
                if (line is null)
                {
                    line = new PurchaseOrderLine { ProductId = item.ProductId };
                    order.Lines.Add(line);
                }
                line.SetDraft(item.Quantity, item.UnitCostKurus);
            }
            if (create) db.Add(order);
            return await RecordAsync(actor, order, key, fingerprint, create ? PurchaseAction.Create : PurchaseAction.Edit, note, stop);
        }, stop);
    }

    internal Task<PurchaseResult> CommandAsync(string hash, Guid key, int id, PurchaseAction action, PurchaseOrderCommand cmd, CancellationToken stop)
    {
        var note = Text(cmd.Note, 500);
        var document = Text(cmd.Document, 100)?.ToUpperInvariant();
        var items = CommandLines(cmd.Lines, allowZero: action == PurchaseAction.Approve);
        var fingerprint = Fingerprint(cmd with { Note = note, Document = document, Lines = items }, id, action);
        return WriteAsync(hash, async actor =>
        {
            var order = await FindAsync(actor, id, stop);
            if (await AlreadyAsync(actor, key, fingerprint, stop) is { } existing)
            {
                if (!CanReplay(actor, order, action)) throw StaffFailure.Denied();
                return existing;
            }
            DemandAction(actor, order, action, cmd.ExpectedVersion);
            var receipt = await ApplyAsync(actor, order, action, note, document, items, cmd.RecommendApproval, stop);
            return await RecordAsync(actor, order, key, fingerprint, action, note, stop, cmd.RecommendApproval, receipt,
                action == PurchaseAction.ReportDifference ? document : null, action == PurchaseAction.ReportDifference ? items : null);
        }, stop);
    }

    private async Task<PurchaseResult> RecordAsync(StaffActor actor, PurchaseOrder order, Guid key, string fingerprint, PurchaseAction action,
        string? note, CancellationToken stop, bool? recommendation = null, PurchaseReceipt? receipt = null, string? document = null,
        PurchaseQuantity[]? differences = null)
    {
        order.Record((PurchaseEventKind)action, actor.User.Id, Now);
        if (order.Id > 0) db.Entry(order).Property(x => x.UpdatedAt).IsModified = true;
        await db.SaveChangesAsync(stop);
        var op = new PurchaseEvent
        {
            OrderId = order.Id, ActorId = actor.User.Id, Key = key, Fingerprint = fingerprint, Action = (PurchaseEventKind)action,
            Status = order.Status, At = Now, Note = note, RecommendedApproval = recommendation, ReceiptId = receipt?.Id,
            Document = document, Differences = differences is null ? null : JsonSerializer.Serialize(differences), Result = ""
        };
        db.Add(op);
        Audit(actor, "purchase-" + action.ToString().ToLowerInvariant(), order.Number, order.WarehouseId);
        await db.SaveChangesAsync(stop);
        var result = new PurchaseResult(order.Id, order.Number, op.Id, (PurchaseStatus)order.Status, order.Version, receipt?.Id);
        op.Result = JsonSerializer.Serialize(result);
        return result;
    }

    private async Task<PurchaseResult?> AlreadyAsync(StaffActor actor, Guid key, string fingerprint, CancellationToken stop)
    {
        var op = await db.Set<PurchaseEvent>().AsNoTracking().SingleOrDefaultAsync(x => x.ActorId == actor.User.Id && x.Key == key, stop);
        if (op is null) return null;
        if (op.Fingerprint != fingerprint) throw StaffFailure.Conflict("İşlem anahtarı farklı bir istek için kullanıldı.");
        return JsonSerializer.Deserialize<PurchaseResult>(op.Result) ?? throw new InvalidOperationException("Missing purchase result.");
    }

    private async Task<PurchaseOrder> FindAsync(StaffActor actor, int id, CancellationToken stop)
    {
        DemandPurchaseUser(actor);
        return await Visible(actor, db.Set<PurchaseOrder>()).Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, stop)
            ?? throw StaffFailure.Missing();
    }

    private static void DemandAction(StaffActor actor, PurchaseOrder order, PurchaseAction action, uint? expected)
    {
        if (!CanAct(actor, order, action)) throw StaffFailure.Denied();
        if (order.Version != expected) throw Stale();
        if (!Actions(actor, order).Contains(action)) throw StaffFailure.Conflict("Sipariş bu işlem için uygun durumda değil.");
    }

    private static bool CanReplay(StaffActor actor, PurchaseOrder order, PurchaseAction action) =>
        CanAct(actor, order, action) || action == PurchaseAction.Cancel && order.Status == PurchaseState.Cancelled &&
        order.CreatedBy == actor.User.Id && At(actor, PurchasePermissions.Manage, order.WarehouseId);

    private async Task DemandActiveSupplierAsync(int supplier, CancellationToken stop)
    {
        if (!await db.Set<Supplier>().AnyAsync(x => x.Id == supplier && x.IsActive, stop))
            throw StaffFailure.Invalid("Etkin bir tedarikçi seçilmelidir.");
    }

    private static readonly Expression<Func<PurchaseOrder, PurchaseOrderRow>> Row = o =>
        new PurchaseOrderRow(o.Id, o.Number, o.SupplierId, o.Supplier.Company, o.WarehouseId, o.Warehouse.Name,
            o.OrderDate, o.ExpectedDate, (PurchaseStatus)o.Status, o.Lines.Sum(l => l.Requested * l.UnitCostKurus),
            o.Lines.Sum(l => l.Approved * l.UnitCostKurus), o.Lines.Sum(l => l.Approved - l.Received - l.Cancelled));

    private async Task<T> WriteAsync<T>(string hash, Func<StaffActor, Task<T>> action, CancellationToken stop)
    {
        try { return await identity.InventoryWriteAsync(hash, action, stop); }
        catch (DbUpdateConcurrencyException) { throw Stale(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" or "23514" })
        { throw StaffFailure.Conflict("Kod, vergi numarası, belge veya miktar mevcut bir kayıtla çakışıyor."); }
        catch (PostgresException e) when (e.SqlState is "23514" or "40001" or "40P01")
        { throw StaffFailure.Conflict("Satın alma işlemi tamamlanamadı. Listeyi yenileyin."); }
    }

    private void Audit(StaffActor actor, string action, string reference, int? warehouse) =>
        db.Add(new AuditLog { ActorUserId = actor.User.Id, Action = action, Reference = reference, LocationId = warehouse, OccurredAt = Now });

    private static int Page(int? value) => value switch
    {
        null => 1, >= 1 and <= 100_000 => value.Value, _ => throw StaffFailure.Invalid("Sayfa geçersiz.")
    };

    private static IOrderedQueryable<T> Ordered<T, TKey>(IQueryable<T> values, Expression<Func<T, TKey>> key, bool desc) =>
        desc ? values.OrderByDescending(key) : values.OrderBy(key);

    private static StaffFailure Stale() => StaffFailure.Conflict("Kayıt güncellendi. Listeyi yenileyin.");

    private static string Fingerprint<T>(T input, int? id, PurchaseAction action) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { id, action, input })));

    private static PurchaseOrderInputLine[] DraftLines(PurchaseOrderInputLine[]? input)
    {
        if (input is null || input.Length is 0 or > 50 || input.Any(x => x is null || x.ProductId < 1 ||
            x.Quantity is < 1 or > 100_000 || x.UnitCostKurus is < 0 or > 1_000_000_000) ||
            input.Select(x => x.ProductId).Distinct().Count() != input.Length)
            throw StaffFailure.Invalid("1–50 farklı ürün, geçerli miktar ve kuruş tutarı girin.");
        return input.OrderBy(x => x.ProductId).ToArray();
    }

    private static PurchaseQuantity[] CommandLines(PurchaseQuantity[]? input, bool allowZero)
    {
        if (input is null) return [];
        if (input.Length > 50 || input.Any(x => x is null || x.ProductId < 1 || x.Quantity < (allowZero ? 0 : 1) || x.Quantity > 100_000) ||
            input.Select(x => x.ProductId).Distinct().Count() != input.Length)
            throw StaffFailure.Invalid("Tekrarsız ürünler ve geçerli miktarlar girin.");
        return input.OrderBy(x => x.ProductId).ToArray();
    }

    private static string Required(string? value, int maximum) => Text(value, maximum) ?? throw StaffFailure.Invalid("Zorunlu alan eksik.");
    private static string? Text(string? value, int maximum)
    {
        var trimmed = value?.Trim();
        if (trimmed?.Length > maximum || trimmed?.Contains('\0') == true) throw StaffFailure.Invalid("Metin geçersiz.");
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
