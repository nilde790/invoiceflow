using Invoices.Api.Data;
using Invoices.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Invoices.Api.Endpoints;

public static class InvoiceEndpoints
{
    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapInvoiceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/invoices").WithTags("Invoices");

        group.MapGet("/", ListInvoices);
        group.MapGet("/{id:guid}", GetInvoice).WithName(nameof(GetInvoice));
        group.MapPost("/", CreateInvoice);

        // Transizioni di stato: l'endpoint carica, chiama il metodo del dominio, salva.
        // Se la transizione non è permessa, il dominio lancia InvalidStateTransitionException (→ 409 nel G2).
        group.MapPost("/{id:guid}/submit", (Guid id, InvoicesDbContext db, CancellationToken ct) =>
            Transition(id, db, invoice => invoice.Submit(), ct));

        group.MapPost("/{id:guid}/approve", (Guid id, ApproveInvoiceRequest request, InvoicesDbContext db, TimeProvider time, CancellationToken ct) =>
            Transition(id, db, invoice => invoice.Approve(request.DecidedBy, time.GetUtcNow()), ct));

        group.MapPost("/{id:guid}/reject", (Guid id, RejectInvoiceRequest request, InvoicesDbContext db, TimeProvider time, CancellationToken ct) =>
            Transition(id, db, invoice => invoice.Reject(request.DecidedBy, request.Reason, time.GetUtcNow()), ct));

        group.MapPost("/{id:guid}/pay", (Guid id, InvoicesDbContext db, TimeProvider time, CancellationToken ct) =>
            Transition(id, db, invoice => invoice.MarkAsPaid(time.GetUtcNow()), ct));

        return app;
    }

    private static async Task<Results<Ok<PagedResponse<InvoiceResponse>>, ValidationProblem>> ListInvoices(
        InvoicesDbContext db, CancellationToken ct,
        InvoiceStatus? status = null, string? supplierVat = null, int page = 1, int pageSize = 20)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["paging"] = [$"page deve essere >= 1 e pageSize tra 1 e {MaxPageSize}."]
            });
        }

        // Filtri e ordinamento sulle ENTITÀ, proiezione nel DTO solo alla fine:
        // EF Core non sa tradurre in SQL un filtro sulle proprietà di un record costruito col costruttore.
        var query = db.Invoices.AsNoTracking();
        if (status is not null)
            query = query.Where(i => i.Status == status);
        if (!string.IsNullOrWhiteSpace(supplierVat))
        {
            var vat = VatNumber.Normalize(supplierVat);
            query = query.Where(i => db.Suppliers.Any(s => s.Id == i.SupplierId && s.VatNumber == vat));
        }

        var totalCount = await query.CountAsync(ct);
        var items = await Project(db, query
                .OrderByDescending(i => i.ReceivedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize))
            .ToListAsync(ct);

        return TypedResults.Ok(new PagedResponse<InvoiceResponse>(items, page, pageSize, totalCount));
    }

    private static async Task<Results<Ok<InvoiceResponse>, NotFound>> GetInvoice(
        Guid id, InvoicesDbContext db, CancellationToken ct)
    {
        var invoice = await Project(db, db.Invoices.Where(i => i.Id == id)).SingleOrDefaultAsync(ct);
        return invoice is null ? TypedResults.NotFound() : TypedResults.Ok(invoice);
    }

    // Dati non validi → DomainValidationException; stessa fattura due volte → violazione dell'indice
    // unico (SupplierId, Number). La risposta 409 con existingInvoiceId è il lavoro del G2.
    private static async Task<Results<CreatedAtRoute<InvoiceResponse>, ValidationProblem>> CreateInvoice(
        CreateInvoiceRequest request, InvoicesDbContext db, TimeProvider time, CancellationToken ct)
    {
        var vat = VatNumber.Normalize(request.SupplierVatNumber);
        var supplierId = await db.Suppliers
            .Where(s => s.VatNumber == vat)
            .Select(s => (Guid?)s.Id)
            .SingleOrDefaultAsync(ct);

        if (supplierId is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.SupplierVatNumber)] = [$"Nessun fornitore con partita IVA {vat}."]
            });
        }

        var invoice = Invoice.Receive(
            supplierId.Value, request.Number, request.IssueDate, request.Currency,
            request.TotalAmount, request.Source ?? "api", time.GetUtcNow());

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(ct);

        var response = await Project(db, db.Invoices.Where(i => i.Id == invoice.Id)).SingleAsync(ct);
        return TypedResults.CreatedAtRoute(response, nameof(GetInvoice), new { id = invoice.Id });
    }

    private static async Task<Results<Ok<InvoiceResponse>, NotFound>> Transition(
        Guid id, InvoicesDbContext db, Action<Invoice> apply, CancellationToken ct)
    {
        var invoice = await db.Invoices.FindAsync([id], ct);
        if (invoice is null)
            return TypedResults.NotFound();

        apply(invoice);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await Project(db, db.Invoices.Where(i => i.Id == id)).SingleAsync(ct));
    }

    /// <summary>Fatture già filtrate + P.IVA del fornitore, proiettate in SQL (una sola query con JOIN).</summary>
    private static IQueryable<InvoiceResponse> Project(InvoicesDbContext db, IQueryable<Invoice> invoices) =>
        from i in invoices.AsNoTracking()
        join s in db.Suppliers on i.SupplierId equals s.Id
        select new InvoiceResponse(
            i.Id, s.VatNumber, i.Number, i.IssueDate, i.Currency, i.TotalAmount, i.Status,
            i.Source, i.ReceivedAt, i.DecidedBy, i.DecidedAt, i.RejectionReason, i.PaidAt);
}
