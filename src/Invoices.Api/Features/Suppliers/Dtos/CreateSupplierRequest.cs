namespace Invoices.Api.Features.Suppliers.Dtos;

/// <summary>Body di <c>POST /api/suppliers</c>.</summary>
public sealed record CreateSupplierRequest(string VatNumber, string Name);
