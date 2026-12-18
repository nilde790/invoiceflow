using Invoices.Api.Common;
using Invoices.Api.Data;
using Invoices.Api.Features.Invoices.Dtos;
using Invoices.Domain;
using Microsoft.EntityFrameworkCore;

namespace Invoices.Api.Features.Invoices;

internal static class InvoiceQueries
{
    public static async Task<PagedResponse<InvoiceResponse>> ListAsync(
        InvoicesDbContext db, InvoiceStatus? status, string? supplierVat, int page, int pageSize, CancellationToken ct)
    {
        // Applica filtri e paginazione sulle entità prima di proiettare il DTO in SQL.
        var query = db.Invoices.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(i => i.Status == status);
        }
        if (!string.IsNullOrWhiteSpace(supplierVat))
        {
            var vat = VatNumber.Normalize(supplierVat);
            query = query.Where(i => db.Suppliers.Any(s => s.Id == i.SupplierId && s.VatNumber == vat));
        }

        var totalCount = await query.CountAsync(ct);
        var pageOfInvoices = query
            .OrderByDescending(i => i.ReceivedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize);
        var items = await ToResponses(db, pageOfInvoices).ToListAsync(ct);

        return new PagedResponse<InvoiceResponse>(items, page, pageSize, totalCount);
    }

    public static Task<InvoiceResponse?> FindResponseAsync(InvoicesDbContext db, Guid id, CancellationToken ct) =>
        ToResponses(db, db.Invoices.Where(i => i.Id == id)).SingleOrDefaultAsync(ct);

    public static Task<InvoiceResponse?> FindResponseByNumberAsync(
        InvoicesDbContext db, Guid supplierId, string number, CancellationToken ct) =>
        ToResponses(db, db.Invoices.Where(i => i.SupplierId == supplierId && i.Number == number))
            .SingleOrDefaultAsync(ct);

    /// <summary>Combina le fatture già filtrate con la partita IVA del fornitore in un JOIN SQL.</summary>
    private static IQueryable<InvoiceResponse> ToResponses(InvoicesDbContext db, IQueryable<Invoice> invoices) =>
        from invoice in invoices.AsNoTracking()
        join supplier in db.Suppliers on invoice.SupplierId equals supplier.Id
        select new InvoiceResponse(
            invoice.Id, supplier.VatNumber, invoice.Number, invoice.IssueDate, invoice.Currency, invoice.TotalAmount,
            invoice.Status, invoice.Source, invoice.ReceivedAt, invoice.DecidedBy, invoice.DecidedAt,
            invoice.RejectionReason, invoice.PaidAt);
}
