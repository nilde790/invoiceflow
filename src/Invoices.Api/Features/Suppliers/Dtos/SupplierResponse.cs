namespace Invoices.Api.Features.Suppliers.Dtos;

/// <summary>Fornitore come lo vede chi chiama l'API.</summary>
public sealed record SupplierResponse(Guid Id, string VatNumber, string Name, DateTimeOffset CreatedAt);
