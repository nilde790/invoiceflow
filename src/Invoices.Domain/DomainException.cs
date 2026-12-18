namespace Invoices.Domain;

/// <summary>Base delle eccezioni di dominio: una regola di business è stata violata.</summary>
public abstract class DomainException(string message) : Exception(message);
