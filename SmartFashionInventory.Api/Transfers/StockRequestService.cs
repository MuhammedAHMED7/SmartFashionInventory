using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Transfers;

internal sealed partial class StockRequestService(InventoryDbContext db, StaffIdentity identity, TimeProvider clock)
{
    private const int PageSize = 25;
    private DbSet<StockRequest> Requests => db.Set<StockRequest>();
    private DateTimeOffset Now => clock.GetUtcNow();

    internal async Task<TransferOptions> OptionsAsync(string hash, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandTransferUser(actor);
        var departments = ScopeOrEmpty(actor, TransferPermissions.Request);
        var warehouses = await db.Set<InventoryLocation>().AsNoTracking().Where(x => x.Kind == LocationKind.Warehouse)
            .OrderBy(x => x.Name).Select(x => new WorkLocation(x.Id, x.Name, (int)x.Kind)).ToArrayAsync(stop);
        return new TransferOptions(warehouses, actor.Profile.Locations
            .Where(x => x.Kind == (int)LocationKind.Department && departments.Contains(x.Id)).ToArray());
    }

    internal async Task<TransferProduct[]> ProductsAsync(string hash, int warehouseId, string? term, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        if (!Has(actor, TransferPermissions.Request)) throw StaffFailure.Denied();
        await LocationAsync(warehouseId, LocationKind.Warehouse, stop);
        var search = Text(term, 80);
        if (search is null || search.Length < 2) return [];
        var key = CatalogText.Key(search);
        var code = search.ToUpperInvariant();
        return await db.Products.AsNoTracking().Where(p => p.IsActive &&
                (p.Sku.Contains(code) || p.NameKey.Contains(key) || p.Barcode != null && p.Barcode.Contains(code)))
            .OrderBy(p => p.NameKey).ThenBy(p => p.Id).Take(30)
            .Select(p => new TransferProduct(p.Id, p.Sku, p.Name)).ToArrayAsync(stop);
    }

    internal async Task<PageResult<StockRequestRow>> ListAsync(string hash, StockRequestQuery input, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandTransferUser(actor);
        var scopes = UserScopes(actor);
        var page = input.Page ?? 1;
        if (page is < 1 or > 100_000) throw StaffFailure.Invalid("Sayfa geçersiz.");
        if (input.Site is int selected && !actor.IsOwner && !scopes.Contains(selected)) throw StaffFailure.Denied();
        var values = Requests.AsNoTracking().Where(x => (actor.IsOwner || scopes.Contains(x.FromLocationId) || scopes.Contains(x.ToLocationId))
            && (x.Status != StockRequestState.Draft || actor.IsOwner || x.RequestedBy == actor.User.Id));
        if (input.Mine == true) values = values.Where(x => x.RequestedBy == actor.User.Id);
        if (input.Site is int site) values = values.Where(x => x.FromLocationId == site || x.ToLocationId == site);
        if (input.Status is { } status) values = values.Where(x => x.Status == (StockRequestState)status);
        if (input.Closed == true) values = values.Where(x => x.Status == StockRequestState.Completed ||
            x.Status == StockRequestState.Rejected || x.Status == StockRequestState.Cancelled);
        if (input.ReadyToShip == true) values = values.Where(x => x.Lines.Any(l => l.Approved > l.Shipped + l.Cancelled));
        if (input.Transit == true) values = values.Where(x => x.Lines.Any(l => l.Shipped > l.Received + l.Returned + l.WrittenOff));
        if (Text(input.Q, 80) is { } q)
        {
            var code = q.ToUpperInvariant();
            values = values.Where(x => x.Number.Contains(code) || x.Lines.Any(l => l.Product.Sku.Contains(code)));
        }
        var total = await values.CountAsync(stop);
        var window = values.OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * PageSize).Take(PageSize);
        var results = await Rows(window).ToArrayAsync(stop);
        return new PageResult<StockRequestRow>(results, total, page, PageSize);
    }

    internal async Task<StockRequestDetail> DetailAsync(string hash, int id, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var request = await RequestAsync(id, stop);
        DemandRead(actor, request);
        return await SnapshotAsync(request, actor, stop);
    }

    internal Task<StockRequestResult> CreateAsync(string hash, Guid key, OpenStockRequest input, CancellationToken stop)
    {
        var lines = Normalize(input.Lines, false);
        var note = Text(input.Note, 500);
        var fingerprint = Fingerprint(new { Action = TransferAction.Create, input.FromLocationId, input.ToLocationId, Note = note, Lines = lines });
        return WriteAsync(hash, async actor =>
        {
            DemandSite(actor, TransferPermissions.Request, input.ToLocationId);
            if (await RepeatAsync(actor, key, fingerprint, stop) is { } previous) return previous;

            await LocationAsync(input.FromLocationId, LocationKind.Warehouse, stop);
            await LocationAsync(input.ToLocationId, LocationKind.Department, stop);
            var ids = lines.Select(x => x.ProductId).ToArray();
            if (await db.Products.CountAsync(p => ids.Contains(p.Id) && p.IsActive, stop) != ids.Length)
                throw StaffFailure.Invalid("Yalnızca aktif ürünler istenebilir.");
            var now = Now;
            var request = new StockRequest
            {
                Number = "ST-" + Guid.NewGuid().ToString("N").ToUpperInvariant(), FromLocationId = input.FromLocationId,
                ToLocationId = input.ToLocationId, RequestedBy = actor.User.Id, CreatedAt = now, Note = note
            };
            request.Touch(now);
            request.Lines.AddRange(lines.Select(line => new StockRequestLine { ProductId = line.ProductId, Requested = line.Quantity }));
            Requests.Add(request);
            await db.SaveChangesAsync(stop);
            return await RecordAsync(request, actor, key, TransferAction.Create, fingerprint, note, stop);
        }, stop);
    }

    internal Task<StockRequestResult> CommandAsync(string hash, int id, Guid key, TransferAction action,
        StockRequestCommand input, CancellationToken stop)
    {
        var note = Text(input.Note, 500);
        var reference = Text(input.Reference, 100)?.ToUpperInvariant();
        TransferQuantity[] lines = input.Lines is null ? [] : Normalize(input.Lines, action == TransferAction.Decide);
        var fingerprint = Fingerprint(new { Id = id, Action = action, input.ExpectedVersion, Note = note, Reference = reference, input.ShipmentId, Lines = lines });
        return WriteAsync(hash, async actor =>
        {
            var request = await RequestAsync(id, stop);
            DemandRead(actor, request);
            DemandActionScope(actor, request, action);
            if (await RepeatAsync(actor, key, fingerprint, stop) is { } previous) return previous;
            if (request.Version != input.ExpectedVersion) throw StaffFailure.Conflict("Talep değişti. Listeyi yenileyin.");
            if (!Actions(actor, request).Contains(action)) throw StaffFailure.Conflict("Talep bu işlem için uygun durumda değil.");
            await ApplyAsync(request, actor, action, note, reference, input.ShipmentId, lines, stop);
            request.Advance((StockWorkflowAction)action);
            request.Touch(Now);
            db.Entry(request).Property(r => r.UpdatedAt).IsModified = true;
            return await RecordAsync(request, actor, key, action, fingerprint, note, stop);
        }, stop);
    }

    private async Task<StockRequestResult> RecordAsync(StockRequest request, StaffActor actor, Guid key, TransferAction action,
        string fingerprint, string? note, CancellationToken stop)
    {
        var operation = new StockRequestEvent
        {
            ActorId = actor.User.Id, RequestId = request.Id, Key = key, Action = (StockWorkflowAction)action,
            Status = request.Status, At = Now, Note = note, Fingerprint = fingerprint, Result = ""
        };
        db.Add(operation);
        db.Add(new AuditLog
        {
            ActorUserId = actor.User.Id, LocationId = action is TransferAction.Decide or TransferAction.Prepare or TransferAction.Ship
                ? request.FromLocationId : request.ToLocationId,
            Action = "transfer-" + action.ToString().ToLowerInvariant(), Reference = request.Number, OccurredAt = operation.At
        });
        await db.SaveChangesAsync(stop);
        var result = new StockRequestResult(request.Id, request.Number, operation.Id, (TransferStatus)request.Status, request.Version);
        operation.Result = JsonSerializer.Serialize(result);
        return result;
    }

    private async Task<StockRequestResult?> RepeatAsync(StaffActor actor, Guid key, string fingerprint, CancellationToken stop)
    {
        var prior = await db.Set<StockRequestEvent>().AsNoTracking().SingleOrDefaultAsync(x => x.ActorId == actor.User.Id && x.Key == key, stop);
        if (prior is null) return null;
        if (prior.Fingerprint != fingerprint) throw StaffFailure.Conflict("İşlem anahtarı farklı bir istek için kullanıldı.");
        return JsonSerializer.Deserialize<StockRequestResult>(prior.Result) ?? throw new InvalidOperationException("Missing transfer result.");
    }

    private async Task<StockRequest> RequestAsync(int id, CancellationToken stop) =>
        await Requests.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == id, stop) ?? throw StaffFailure.Missing();

    private async Task<InventoryLocation> LocationAsync(int id, LocationKind kind, CancellationToken stop) =>
        await db.Set<InventoryLocation>().FirstOrDefaultAsync(x => x.Id == id && x.Kind == kind, stop)
            ?? throw StaffFailure.Invalid("Talep için depo ve reyon seçilmelidir.");

    private IQueryable<StockRequestRow> Rows(IQueryable<StockRequest> requests) =>
        from x in requests
        join source in db.Set<InventoryLocation>() on x.FromLocationId equals source.Id
        join destination in db.Set<InventoryLocation>() on x.ToLocationId equals destination.Id
        join employee in db.Set<User>() on x.RequestedBy equals employee.Id
        orderby x.UpdatedAt descending, x.Id descending
        select new StockRequestRow(x.Id, x.Number, employee.DisplayName, source.Id, source.Name, destination.Id, destination.Name,
            (TransferStatus)x.Status, x.Lines.Sum(l => l.Shipped - l.Received - l.Returned - l.WrittenOff), x.UpdatedAt);

    private async Task<StockRequestDetail> SnapshotAsync(StockRequest request, StaffActor actor, CancellationToken stop)
    {
        var row = await Rows(Requests.AsNoTracking().Where(x => x.Id == request.Id)).SingleAsync(stop);
        var items = await (from item in db.Set<StockRequestLine>().AsNoTracking()
                           where item.RequestId == request.Id
                           orderby item.Product.Sku
                           select new StockRequestItem(item.ProductId, item.Product.Sku, item.Product.Name, item.Requested, item.Approved,
                               item.Approved - item.Shipped - item.Cancelled, item.Shipped, item.Received, item.Cancelled,
                               item.Returned, item.WrittenOff, item.Approved - item.Cancelled - item.Received - item.Returned - item.WrittenOff,
                               item.Shipped - item.Received - item.Returned - item.WrittenOff)).ToArrayAsync(stop);
        var batches = await (from batch in db.Set<StockTransfer>().AsNoTracking()
                             join user in db.Set<User>() on batch.ActorId equals user.Id
                             where batch.RequestId == request.Id
                             orderby batch.Id
                             select new StockTransferBatch(batch.Id, batch.ShipmentId, (TransferAction)batch.Kind, batch.Reference,
                                 user.DisplayName, batch.At, batch.Note,
                                 (from item in batch.Lines
                                  join line in db.Set<StockRequestLine>() on item.RequestLineId equals line.Id
                                  orderby line.Product.Sku
                                  select new StockTransferItem(line.ProductId, line.Product.Sku, item.Quantity,
                                      item.Received, item.Settled, item.Reported)).ToArray())).ToArrayAsync(stop);
        var log = await (from op in db.Set<StockRequestEvent>().AsNoTracking()
                         join user in db.Set<User>() on op.ActorId equals user.Id
                         where op.RequestId == request.Id
                         orderby op.Id
                         select new StockRequestHistory((TransferAction)op.Action, (TransferStatus)op.Status, user.DisplayName,
                             op.At, op.Note)).ToArrayAsync(stop);
        return new StockRequestDetail(row, request.Version, request.CreatedAt, request.Note, items, batches, log, Actions(actor, request));
    }

    private async Task<T> WriteAsync<T>(string hash, Func<StaffActor, Task<T>> work, CancellationToken stop)
    {
        try { return await identity.InventoryWriteAsync(hash, work, stop); }
        catch (DbUpdateConcurrencyException) { throw StaffFailure.Conflict("Talep veya stok değişti. Listeyi yenileyin."); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" or "23514" })
        { throw StaffFailure.Conflict("Talep, belge numarası veya stok miktarı çakışıyor."); }
        catch (PostgresException e) when (e.SqlState is "23514" or "40001" or "40P01")
        { throw StaffFailure.Conflict("Stok işlemi tamamlanamadı. Listeyi yenileyin."); }
    }

    private static string Fingerprint<T>(T input) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input)));

    private static TransferQuantity[] Normalize(TransferQuantity[]? lines, bool allowZero)
    {
        if (lines is null || lines.Length is 0 or > 50 || lines.Any(x => x is null || x.ProductId <= 0 ||
            x.Quantity < (allowZero ? 0 : 1) || x.Quantity > 100_000) ||
            lines.Select(x => x.ProductId).Distinct().Count() != lines.Length)
            throw StaffFailure.Invalid("1–50 farklı ürün ve geçerli miktar girin.");
        return lines.OrderBy(x => x.ProductId).ToArray();
    }

    private static string? Text(string? value, int maximum)
    {
        var trimmed = value?.Trim();
        if (trimmed?.Length > maximum || trimmed?.Contains('\0') == true) throw StaffFailure.Invalid("Metin geçersiz.");
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
