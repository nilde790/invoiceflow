namespace Invoices.Domain;

/// <summary>Si è tentato un cambio di stato non previsto (es. approvare una fattura già pagata). Diventa un 409.</summary>
public sealed class InvalidStateTransitionException(InvoiceStatus from, string action)
    : DomainException($"Impossibile eseguire '{action}' su una fattura in stato {from}.")
{
    public InvoiceStatus From { get; } = from;
    public string Action { get; } = action;
}
