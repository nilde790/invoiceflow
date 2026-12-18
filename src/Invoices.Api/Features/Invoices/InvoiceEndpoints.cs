using Invoices.Api.Common;
using Invoices.Api.Data;
using Invoices.Api.Features.Invoices.Dtos;
using Invoices.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Invoices.Api.Features.Invoices;

public static class InvoiceEndpoints
{
    private const string GetInvoiceRoute = "GetInvoice";
    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapInvoiceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/invoices").WithTags("Invoices");

        group.MapGet("/", ListInvoicesAsync).WithName("ListInvoices");
        group.MapGet("/{id:guid}", GetInvoiceAsync).WithName(GetInvoiceRoute);
        group.MapPost("/", CreateInvoiceAsync).WithName("CreateInvoice")
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/submit", SubmitInvoiceAsync).WithName("SubmitInvoice")
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/{id:guid}/approve", ApproveInvoiceAsync).WithName("ApproveInvoice")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/{id:guid}/reject", RejectInvoiceAsync).WithName("RejectInvoice")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPost("/{id:guid}/pay", PayInvoiceAsync).WithName("PayInvoice")
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<Results<Ok<PagedResponse<InvoiceResponse>>, ValidationProblem>> ListInvoicesAsync(
        InvoicesDbContext db,
        CancellationToken ct,
        InvoiceStatus? status = null,
        string? supplierVat = null,
        int page = 1,
        int pageSize = 20)
    {
        var errors = new Dictionary<string, string[]>();
        if (page < 1)
        {
            errors[nameof(page)] = ["Deve essere maggiore o uguale a 1."];
        }
        if (pageSize is < 1 or > MaxPageSize)
        {
            errors[nameof(pageSize)] = [$"Deve essere compreso tra 1 e {MaxPageSize}."];
        }
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var invoices = await InvoiceQueries.ListAsync(db, status, supplierVat, page, pageSize, ct);
        return TypedResults.Ok(invoices);
    }

    private static async Task<Results<Ok<InvoiceResponse>, NotFound>> GetInvoiceAsync(
        Guid id, InvoicesDbContext db, CancellationToken ct)
    {
        var invoice = await InvoiceQueries.FindResponseAsync(db, id, ct);
        return invoice is null ? TypedResults.NotFound() : TypedResults.Ok(invoice);
    }

    // DuplicateInvoiceHandler traduce la violazione dell'indice su fornitore e numero in HTTP 409.
    private static async Task<Results<CreatedAtRoute<InvoiceResponse>, ValidationProblem>> CreateInvoiceAsync(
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
                [nameof(request.SupplierVatNumber)] = [$"Nessun fornitore con partita IVA {vat}."],
            });
        }

        var invoice = Invoice.Receive(
            supplierId.Value, request.Number, request.IssueDate, request.Currency,
            request.TotalAmount, request.Source, time.GetUtcNow());

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(ct);

        var response = (await InvoiceQueries.FindResponseAsync(db, invoice.Id, ct))!;
        return TypedResults.CreatedAtRoute(response, GetInvoiceRoute, new { id = invoice.Id });
    }

    // ── Transizioni di stato ──────────────────────────────────────────────
    // L'endpoint carica la fattura, applica la transizione nel dominio e salva.
    // InvalidStateTransitionHandler traduce le transizioni vietate in HTTP 409.

    private static Task<Results<Ok<InvoiceResponse>, NotFound>> SubmitInvoiceAsync(
        Guid id, InvoicesDbContext db, CancellationToken ct) =>
        ApplyTransitionAsync(db, id, invoice => invoice.Submit(), ct);

    private static Task<Results<Ok<InvoiceResponse>, NotFound>> ApproveInvoiceAsync(
        Guid id, ApproveInvoiceRequest request, InvoicesDbContext db, TimeProvider time, CancellationToken ct) =>
        ApplyTransitionAsync(db, id, invoice => invoice.Approve(request.DecidedBy, time.GetUtcNow()), ct);

    private static Task<Results<Ok<InvoiceResponse>, NotFound>> RejectInvoiceAsync(
        Guid id, RejectInvoiceRequest request, InvoicesDbContext db, TimeProvider time, CancellationToken ct) =>
        ApplyTransitionAsync(db, id, invoice => invoice.Reject(request.DecidedBy, request.Reason, time.GetUtcNow()), ct);

    private static Task<Results<Ok<InvoiceResponse>, NotFound>> PayInvoiceAsync(
        Guid id, InvoicesDbContext db, TimeProvider time, CancellationToken ct) =>
        ApplyTransitionAsync(db, id, invoice => invoice.MarkAsPaid(time.GetUtcNow()), ct);

    private static async Task<Results<Ok<InvoiceResponse>, NotFound>> ApplyTransitionAsync(
        InvoicesDbContext db, Guid id, Action<Invoice> transition, CancellationToken ct)
    {
        // FindAsync restituisce un'entità TRACCIATA: SaveChanges vede cosa è cambiato e genera l'UPDATE.
        var invoice = await db.Invoices.FindAsync([id], ct);
        if (invoice is null)
        {
            return TypedResults.NotFound();
        }

        transition(invoice);
        await db.SaveChangesAsync(ct);

        var response = (await InvoiceQueries.FindResponseAsync(db, id, ct))!;
        return TypedResults.Ok(response);
    }
}
