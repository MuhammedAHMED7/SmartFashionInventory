using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Purchasing;

internal sealed partial class PurchasingService
{
    internal async Task<PageResult<SupplierRow>> SuppliersAsync(string hash, PurchaseQuery query, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandBuyer(actor);
        var candidates = db.Set<Supplier>().AsNoTracking();
        if (query.Active is bool active) candidates = candidates.Where(x => x.IsActive == active);
        if (Text(query.Q, 80) is { } term)
        {
            var key = CatalogText.Key(term);
            var code = term.ToUpperInvariant();
            candidates = candidates.Where(x => x.CompanyKey.Contains(key) || x.Code.Contains(code) ||
                x.TaxNumber != null && x.TaxNumber.Contains(term));
        }
        var page = Page(query.Page);
        var total = await candidates.CountAsync(stop);
        var sortCode = query.Sort == "code";
        var ordered = sortCode
            ? Ordered(candidates, x => x.Code, query.Desc == true)
            : Ordered(candidates, x => x.CompanyKey, query.Desc == true);
        var rows = await ordered.ThenBy(x => x.Id).Skip((page - 1) * PageSize).Take(PageSize)
            .Select(x => new SupplierRow(x.Id, x.Code, x.Company, x.Contact, x.Phone, x.Email, x.IsActive)).ToArrayAsync(stop);
        return new PageResult<SupplierRow>(rows, total, page, PageSize);
    }

    internal async Task<SupplierDetail> SupplierAsync(string hash, int id, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandBuyer(actor);
        return ToDetail(await db.Set<Supplier>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, stop) ?? throw StaffFailure.Missing());
    }

    internal Task<SupplierDetail> SaveSupplierAsync(string hash, int? id, SaveSupplier input, CancellationToken stop) =>
        WriteAsync(hash, async actor =>
        {
            DemandBuyer(actor);
            var code = Required(input.Code, 30).ToUpperInvariant();
            var company = Required(input.Company, 160);
            var phone = Text(input.Phone, 32);
            var email = Text(input.Email, 160);
            var tax = Text(input.TaxNumber, 11);
            if (code.Length < 2 || !char.IsAsciiLetterOrDigit(code[0]) ||
                code.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not ('-' or '_')))
                throw StaffFailure.Invalid("Tedarikçi kodu 2–30 harf, rakam, tire veya alt çizgi içermelidir.");
            if (phone is not null && (phone.Count(char.IsAsciiDigit) < 7 || phone.Any(x => !char.IsAsciiDigit(x) && !" +-().".Contains(x))))
                throw StaffFailure.Invalid("Telefon numarası geçersiz.");
            if (email is not null && (!MailAddress.TryCreate(email, out var parsed) || !string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase)))
                throw StaffFailure.Invalid("E-posta adresi geçersiz.");
            if (tax is not null && (tax.Length is not (10 or 11) || tax.Any(x => !char.IsAsciiDigit(x))))
                throw StaffFailure.Invalid("Vergi numarası 10 veya 11 rakam olmalıdır.");

            var at = Now;
            Supplier entity;
            var archived = false;
            var reactivated = false;
            if (id is int key)
            {
                entity = await db.Set<Supplier>().FindAsync([key], stop) ?? throw StaffFailure.Missing();
                if (input.ExpectedVersion != entity.Version) throw Stale();
                archived = entity.IsActive && !input.Active;
                reactivated = !entity.IsActive && input.Active;
            }
            else
            {
                if (input.ExpectedVersion.HasValue) throw StaffFailure.Invalid("Yeni tedarikçi için sürüm girilmez.");
                entity = new Supplier { Code = code, Company = company, CompanyKey = CatalogText.Key(company), CreatedAt = at };
                db.Add(entity);
            }

            entity.Code = code;
            entity.Company = company;
            entity.CompanyKey = CatalogText.Key(company);
            entity.Contact = Text(input.Contact, 120);
            entity.Phone = phone;
            entity.Email = email;
            entity.Address = Text(input.Address, 500);
            entity.TaxNumber = tax;
            entity.TaxOffice = Text(input.TaxOffice, 120);
            entity.Note = Text(input.Note, 500);
            entity.IsActive = input.Active;
            entity.UpdatedAt = at;
            await db.SaveChangesAsync(stop);
            Audit(actor, id is null ? "supplier-created" : archived ? "supplier-archived" : reactivated ? "supplier-reactivated" : "supplier-edited",
                $"supplier:{entity.Id}", null);
            return ToDetail(entity);
        }, stop);

    private static SupplierDetail ToDetail(Supplier x) => new(
        new SupplierRow(x.Id, x.Code, x.Company, x.Contact, x.Phone, x.Email, x.IsActive),
        x.Address, x.TaxNumber, x.TaxOffice, x.Note, x.CreatedAt, x.UpdatedAt, x.Version);
}
