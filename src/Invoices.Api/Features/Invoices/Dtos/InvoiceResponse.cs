using Invoices.Domain;

namespace Invoices.Api.Features.Invoices.Dtos;

/// <summary>Fattura come la vede chi chiama l'API, con la partita IVA del fornitore al posto del suo Id.</summary>
public sealed record InvoiceResponse(
    Guid Id,
    string SupplierVatNumber,
    string Number,
    DateOnly IssueDate,
    string Currency,
    decimal TotalAmount,
    InvoiceStatus Status,
    string Source,
    DateTimeOffset ReceivedAt,
    string? DecidedBy,
    DateTimeOffset? DecidedAt,
    string? RejectionReason,
    DateTimeOffset? PaidAt);
