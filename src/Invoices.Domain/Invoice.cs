namespace Invoices.Domain;

/// <summary>
/// Fattura di un fornitore. Lo stato cambia SOLO attraverso i metodi di questa classe:
/// è qui che il dominio garantisce che una fattura non possa, per esempio, tornare in attesa dopo il pagamento.
/// </summary>
public sealed class Invoice
{
    // Limiti dei campi: li usa sia la validazione qui sotto sia la mappatura EF Core (una sola fonte di verità).
    public const int NumberMaxLength = 50;
    public const int CurrencyLength = 3;
    public const int SourceMaxLength = 50;
    public const int DecidedByMaxLength = 100;
    public const int RejectionReasonMaxLength = 500;

    private const string UnknownSource = "unknown";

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
    /// <param name="source">Chi ha inviato la fattura (es. "uipath-robot"); se manca vale "unknown".</param>
    public static Invoice Receive(
        Guid supplierId, string number, DateOnly issueDate, string currency,
        decimal totalAmount, string? source, DateTimeOffset receivedAt)
    {
        if (supplierId == Guid.Empty)
        {
            throw new DomainValidationException("Il fornitore è obbligatorio.");
        }
        if (string.IsNullOrWhiteSpace(number))
        {
            throw new DomainValidationException("Il numero della fattura è obbligatorio.");
        }
        if (number.Trim().Length > NumberMaxLength)
        {
            throw new DomainValidationException($"Il numero della fattura supera i {NumberMaxLength} caratteri.");
        }
        if (totalAmount <= 0)
        {
            throw new DomainValidationException("L'importo totale deve essere maggiore di zero.");
        }
        if (currency.Length != CurrencyLength || !currency.All(char.IsAsciiLetter))
        {
            throw new DomainValidationException($"Valuta non valida: '{currency}' (atteso un codice ISO 4217, es. EUR).");
        }
        if (source?.Trim().Length > SourceMaxLength)
        {
            throw new DomainValidationException($"La sorgente supera i {SourceMaxLength} caratteri.");
        }

        return new Invoice
        {
            Id = Guid.CreateVersion7(),
            SupplierId = supplierId,
            Number = number.Trim(),
            IssueDate = issueDate,
            Currency = currency.ToUpperInvariant(),
            TotalAmount = decimal.Round(totalAmount, 2),
            Source = string.IsNullOrWhiteSpace(source) ? UnknownSource : source.Trim(),
            Status = InvoiceStatus.Received,
            ReceivedAt = receivedAt,
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // MACCHINA A STATI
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
    // - decidedBy oltre DecidedByMaxLength, reason oltre RejectionReasonMaxLength → DomainValidationException
    //   (altrimenti l'errore arriverebbe dal database, molto meno chiaro).
    // - pay valorizza PaidAt.
    //
    // InvoiceStateMachineTests verifica le transizioni e le regole di validazione.
    // ─────────────────────────────────────────────────────────────────────────

    public void Submit()
    {
        if(Status != InvoiceStatus.Received)
        {
            throw new InvalidStateTransitionException(Status, "submit");
        }
        Status = InvoiceStatus.PendingApproval;
    }

    public void Approve(string decidedBy, DateTimeOffset decidedAt)
    {
        if (Status != InvoiceStatus.Received && Status != InvoiceStatus.PendingApproval)
        {
            throw new InvalidStateTransitionException(Status, "approve");
        }

        if (string.IsNullOrWhiteSpace(decidedBy))
        {
            throw new DomainValidationException("Indicare chi ha approvato la fattura.");
        }

        var trimmedDecidedBy = decidedBy.Trim();
        if (trimmedDecidedBy.Length > DecidedByMaxLength)
        {
            throw new DomainValidationException($"L'identificativo di chi ha approvato supera i {DecidedByMaxLength} caratteri.");
        }

        DecidedBy = trimmedDecidedBy;
        DecidedAt = decidedAt;
        Status = InvoiceStatus.Approved;
    }

    public void Reject(string decidedBy, string reason, DateTimeOffset decidedAt)
    {
        if (Status != InvoiceStatus.PendingApproval)
        {
            throw new InvalidStateTransitionException(Status, "reject");
        }

        if (string.IsNullOrWhiteSpace(decidedBy))
        {
            throw new DomainValidationException("Indicare chi ha rifiutato la fattura.");
        }

        var trimmedDecidedBy = decidedBy.Trim();
        if (trimmedDecidedBy.Length > DecidedByMaxLength)
        {
            throw new DomainValidationException($"L'identificativo di chi ha rifiutato supera i {DecidedByMaxLength} caratteri.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainValidationException("Il motivo del rifiuto è obbligatorio.");
        }

        var trimmedReason = reason.Trim();
        if (trimmedReason.Length > RejectionReasonMaxLength)
        {
            throw new DomainValidationException($"Il motivo del rifiuto supera i {RejectionReasonMaxLength} caratteri.");
        }

        DecidedBy = trimmedDecidedBy;
        DecidedAt = decidedAt;
        RejectionReason = trimmedReason;
        Status = InvoiceStatus.Rejected;
    }

    public void MarkAsPaid(DateTimeOffset paidAt)
    {
        if (Status != InvoiceStatus.Approved)
        {
            throw new InvalidStateTransitionException(Status, "pay");
        }

        PaidAt = paidAt;
        Status = InvoiceStatus.Paid;
    }
}
