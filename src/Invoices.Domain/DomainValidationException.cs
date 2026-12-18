namespace Invoices.Domain;

/// <summary>Un dato non rispetta le regole del dominio (es. importo negativo). Diventa un 400.</summary>
public sealed class DomainValidationException(string message) : DomainException(message);
