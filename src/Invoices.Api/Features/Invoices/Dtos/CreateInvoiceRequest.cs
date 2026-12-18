namespace Invoices.Api.Features.Invoices.Dtos;

/// <summary>Body di <c>POST /api/invoices</c>. Solo <see cref="Source"/> è facoltativo: ha un valore di default.</summary>
public sealed record CreateInvoiceRequest(
    string SupplierVatNumber,
    string Number,
    DateOnly IssueDate,
    string Currency,
    decimal TotalAmount,
    string? Source = null);
