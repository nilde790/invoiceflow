namespace Invoices.Api.Features.Invoices.Dtos;

/// <summary>Body di <c>POST /api/invoices/{id}/reject</c>.</summary>
public sealed record RejectInvoiceRequest(string DecidedBy, string Reason);
