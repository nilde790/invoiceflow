namespace Invoices.Domain;

/// <summary>Anagrafica di un fornitore. La partita IVA lo identifica in modo univoco.</summary>
public sealed class Supplier
{
    public const int NameMaxLength = 200;

    public Guid Id { get; private set; }
    public string VatNumber { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    // Usato da EF Core per materializzare l'entità dal database.
    private Supplier() { }

    public Supplier(string vatNumber, string name, DateTimeOffset createdAt)
    {
        var normalized = Domain.VatNumber.Normalize(vatNumber);
        if (!Domain.VatNumber.HasValidFormat(normalized))
        {
            throw new DomainValidationException($"Partita IVA non valida: '{vatNumber}'.");
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Il nome del fornitore è obbligatorio.");
        }
        if (name.Trim().Length > NameMaxLength)
        {
            throw new DomainValidationException($"Il nome del fornitore supera i {NameMaxLength} caratteri.");
        }

        Id = Guid.CreateVersion7();
        VatNumber = normalized;
        Name = name.Trim();
        CreatedAt = createdAt;
    }
}
