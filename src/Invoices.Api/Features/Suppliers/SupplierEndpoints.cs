using Invoices.Api.Data;
using Invoices.Api.Features.Suppliers.Dtos;
using Invoices.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Invoices.Api.Features.Suppliers;

public static class SupplierEndpoints
{
    private const string GetSupplierRoute = "GetSupplier";

    public static IEndpointRouteBuilder MapSupplierEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/suppliers").WithTags("Suppliers");

        group.MapGet("/", ListSuppliersAsync).WithName("ListSuppliers");
        group.MapGet("/{vatNumber}", GetSupplierAsync).WithName(GetSupplierRoute);
        group.MapPost("/", CreateSupplierAsync).WithName("CreateSupplier")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<Ok<List<SupplierResponse>>> ListSuppliersAsync(
        InvoicesDbContext db, CancellationToken ct)
    {
        var suppliers = await db.Suppliers
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new SupplierResponse(s.Id, s.VatNumber, s.Name, s.CreatedAt))
            .ToListAsync(ct);

        return TypedResults.Ok(suppliers);
    }

    private static async Task<Results<Ok<SupplierResponse>, NotFound>> GetSupplierAsync(
        string vatNumber, InvoicesDbContext db, CancellationToken ct)
    {
        var normalized = VatNumber.Normalize(vatNumber);
        var supplier = await db.Suppliers
            .AsNoTracking()
            .Where(s => s.VatNumber == normalized)
            .Select(s => new SupplierResponse(s.Id, s.VatNumber, s.Name, s.CreatedAt))
            .SingleOrDefaultAsync(ct);

        return supplier is null ? TypedResults.NotFound() : TypedResults.Ok(supplier);
    }

    // DomainValidationHandler traduce gli errori di validazione del fornitore in HTTP 400.
    // DuplicateSupplierHandler traduce la violazione dell'indice unico della partita IVA in HTTP 409.
    private static async Task<CreatedAtRoute<SupplierResponse>> CreateSupplierAsync(
        CreateSupplierRequest request, InvoicesDbContext db, TimeProvider time, CancellationToken ct)
    {
        var supplier = new Supplier(request.VatNumber, request.Name, time.GetUtcNow());
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(ct);

        var response = new SupplierResponse(supplier.Id, supplier.VatNumber, supplier.Name, supplier.CreatedAt);
        return TypedResults.CreatedAtRoute(response, GetSupplierRoute, new { vatNumber = supplier.VatNumber });
    }
}
