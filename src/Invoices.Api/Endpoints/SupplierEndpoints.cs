using Invoices.Api.Data;
using Invoices.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Invoices.Api.Endpoints;

public static class SupplierEndpoints
{
    public static IEndpointRouteBuilder MapSupplierEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/suppliers").WithTags("Suppliers");

        group.MapGet("/", ListSuppliers);
        group.MapGet("/{vatNumber}", GetSupplier).WithName(nameof(GetSupplier));
        group.MapPost("/", CreateSupplier);

        return app;
    }

    private static async Task<Ok<List<SupplierResponse>>> ListSuppliers(InvoicesDbContext db, CancellationToken ct)
    {
        var suppliers = await db.Suppliers
            .OrderBy(s => s.Name)
            .Select(s => new SupplierResponse(s.Id, s.VatNumber, s.Name, s.CreatedAt))
            .ToListAsync(ct);

        return TypedResults.Ok(suppliers);
    }

    private static async Task<Results<Ok<SupplierResponse>, NotFound>> GetSupplier(
        string vatNumber, InvoicesDbContext db, CancellationToken ct)
    {
        var normalized = VatNumber.Normalize(vatNumber);
        var supplier = await db.Suppliers
            .Where(s => s.VatNumber == normalized)
            .Select(s => new SupplierResponse(s.Id, s.VatNumber, s.Name, s.CreatedAt))
            .SingleOrDefaultAsync(ct);

        return supplier is null ? TypedResults.NotFound() : TypedResults.Ok(supplier);
    }

    // P.IVA malformata → DomainValidationException; P.IVA già presente → violazione dell'indice unico.
    // Tradurle in 400 / 409 Problem Details è il lavoro del G2 (gestione errori).
    private static async Task<CreatedAtRoute<SupplierResponse>> CreateSupplier(
        CreateSupplierRequest request, InvoicesDbContext db, TimeProvider time, CancellationToken ct)
    {
        var supplier = new Supplier(request.VatNumber, request.Name, time.GetUtcNow());
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(ct);

        var response = new SupplierResponse(supplier.Id, supplier.VatNumber, supplier.Name, supplier.CreatedAt);
        return TypedResults.CreatedAtRoute(response, nameof(GetSupplier), new { vatNumber = supplier.VatNumber });
    }
}
