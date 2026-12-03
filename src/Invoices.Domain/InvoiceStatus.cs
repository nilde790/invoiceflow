namespace Invoices.Domain;

/// <summary>Stati possibili di una fattura. Le transizioni valide sono in <see cref="Invoice"/>.</summary>
public enum InvoiceStatus
{
    Received,
    PendingApproval,
    Approved,
    Rejected,
    Paid
}
