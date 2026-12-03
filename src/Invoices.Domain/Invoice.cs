namespace Invoices.Domain;

/// <summary>
/// Fattura di un fornitore. Lo stato cambia SOLO attraverso i metodi di questa classe:
/// è qui che il dominio garantisce che una fattura non possa, per esempio, tornare in attesa dopo il pagamento.
/// </summary>
public sealed class Invoice
{
    public Guid Id { get; private set; }
    public Guid SupplierId { get; private set; }
    public string Number { get; private set; } = null!;
    public DateOnly IssueDate { get; private set; }
    public string Currency { get; private set; } = null!;
    public decimal TotalAmount { get; private set; }
    public string Source { get; private set; } = null!;
    public InvoiceStatus Status { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }

    public string? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? RejectionReason { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    private Invoice() { }

    /// <summary>Registra una fattura appena arrivata, in stato <see cref="InvoiceStatus.Received"/>.</summary>
    public static Invoice Receive(
        Guid supplierId, string number, DateOnly issueDate, string currency,
        decimal totalAmount, string source, DateTimeOffset receivedAt)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainValidationException("Il numero della fattura è obbligatorio.");
        if (totalAmount <= 0)
            throw new DomainValidationException("L'importo totale deve essere maggiore di zero.");
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetter))
            throw new DomainValidationException($"Valuta non valida: '{currency}' (atteso un codice ISO 4217, es. EUR).");

        return new Invoice
        {
            Id = Guid.CreateVersion7(),
            SupplierId = supplierId,
            Number = number.Trim(),
            IssueDate = issueDate,
            Currency = currency.ToUpperInvariant(),
            TotalAmount = decimal.Round(totalAmount, 2),
            Source = string.IsNullOrWhiteSpace(source) ? "unknown" : source.Trim(),
            Status = InvoiceStatus.Received,
            ReceivedAt = receivedAt
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // MACCHINA A STATI: DA IMPLEMENTARE (tu)
    //
    //   Received ──submit──▶ PendingApproval
    //   Received ──approve──▶ Approved          (approvazione automatica sotto soglia)
    //   PendingApproval ──approve──▶ Approved
    //   PendingApproval ──reject──▶ Rejected    (motivo obbligatorio)
    //   Approved ──pay──▶ Paid
    //
    // Regole:
    // - Qualsiasi transizione non elencata lancia InvalidStateTransitionException(Status, "<azione>").
    // - approve e reject valorizzano DecidedBy e DecidedAt; reject anche RejectionReason.
    // - decidedBy e reason vuoti o solo spazi → DomainValidationException.
    // - pay valorizza PaidAt.
    //
    // I test in tests/Invoices.Domain.Tests/InvoiceStateMachineTests.cs descrivono il comportamento
    // atteso: quando passano tutti, la macchina a stati è finita.
    // ─────────────────────────────────────────────────────────────────────────

    public void Submit() =>
        throw new NotImplementedException();

    public void Approve(string decidedBy, DateTimeOffset decidedAt) =>
        throw new NotImplementedException();

    public void Reject(string decidedBy, string reason, DateTimeOffset decidedAt) =>
        throw new NotImplementedException();

    public void MarkAsPaid(DateTimeOffset paidAt) =>
        throw new NotImplementedException();
}
