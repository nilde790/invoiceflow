namespace Invoices.Api.Features.Invoices.Dtos;

/// <summary>Body di <c>POST /api/invoices/{id}/approve</c>.</summary>
public sealed record ApproveInvoiceRequest(string DecidedBy);
