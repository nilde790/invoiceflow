using Invoices.Domain;

namespace Invoices.Api.Endpoints;

// DTO: la forma del JSON esposto. Separati dalle entità così il contratto HTTP
// non cambia se cambia il modello di persistenza (e viceversa).

public sealed record CreateSupplierRequest(string VatNumber, string Name);

public sealed record SupplierResponse(Guid Id, string VatNumber, string Name, DateTimeOffset CreatedAt);

public sealed record CreateInvoiceRequest(
    string SupplierVatNumber,
    string Number,
    DateOnly IssueDate,
    string Currency,
    decimal TotalAmount,
    string? Source);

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

public sealed record ApproveInvoiceRequest(string DecidedBy);

public sealed record RejectInvoiceRequest(string DecidedBy, string Reason);

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
