namespace Invoices.Domain;

/// <summary>Base delle eccezioni di dominio: una regola di business è stata violata.</summary>
public abstract class DomainException(string message) : Exception(message);

/// <summary>Un dato non rispetta le regole del dominio (es. importo negativo).</summary>
public sealed class DomainValidationException(string message) : DomainException(message);

/// <summary>Si è tentato un cambio di stato non previsto (es. approvare una fattura già pagata).</summary>
public sealed class InvalidStateTransitionException(InvoiceStatus from, string action)
    : DomainException($"Impossibile eseguire '{action}' su una fattura in stato {from}.")
{
    public InvoiceStatus From { get; } = from;
    public string Action { get; } = action;
}
