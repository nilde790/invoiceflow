using Invoices.Domain;

namespace Invoices.Domain.Tests;

/// <summary>
/// Specifica della macchina a stati della fattura.
/// Quando tutti questi test passano, Invoice.Submit/Approve/Reject/MarkAsPaid sono completi.
/// </summary>
public sealed class InvoiceStateMachineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private static Invoice NewInvoice() =>
        Invoice.Receive(Guid.NewGuid(), "2026/118", new DateOnly(2026, 11, 15), "EUR", 1250m, "test", Now);

    private static Invoice InStatus(InvoiceStatus status)
    {
        var invoice = NewInvoice();
        switch (status)
        {
            case InvoiceStatus.Received:
                break;
            case InvoiceStatus.PendingApproval:
                invoice.Submit();
                break;
            case InvoiceStatus.Approved:
                invoice.Approve("system", Now);
                break;
            case InvoiceStatus.Rejected:
                invoice.Submit();
                invoice.Reject("mario.rossi", "Importo errato", Now);
                break;
            case InvoiceStatus.Paid:
                invoice.Approve("system", Now);
                invoice.MarkAsPaid(Now);
                break;
        }
        return invoice;
    }

    // ── Transizioni valide ────────────────────────────────────────────────

    [Fact]
    public void A_new_invoice_is_received()
    {
        Assert.Equal(InvoiceStatus.Received, NewInvoice().Status);
    }

    [Fact]
    public void Submit_moves_a_received_invoice_to_pending_approval()
    {
        var invoice = NewInvoice();

        invoice.Submit();

        Assert.Equal(InvoiceStatus.PendingApproval, invoice.Status);
    }

    [Theory]
    [InlineData(InvoiceStatus.Received)]
    [InlineData(InvoiceStatus.PendingApproval)]
    public void Approve_works_from_received_and_pending_approval(InvoiceStatus from)
    {
        var invoice = InStatus(from);

        invoice.Approve("mario.rossi", Now);

        Assert.Equal(InvoiceStatus.Approved, invoice.Status);
        Assert.Equal("mario.rossi", invoice.DecidedBy);
        Assert.Equal(Now, invoice.DecidedAt);
    }

    [Fact]
    public void Reject_moves_a_pending_invoice_to_rejected_and_keeps_the_reason()
    {
        var invoice = InStatus(InvoiceStatus.PendingApproval);

        invoice.Reject("mario.rossi", "Importo errato", Now);

        Assert.Equal(InvoiceStatus.Rejected, invoice.Status);
        Assert.Equal("mario.rossi", invoice.DecidedBy);
        Assert.Equal("Importo errato", invoice.RejectionReason);
        Assert.Equal(Now, invoice.DecidedAt);
    }

    [Fact]
    public void MarkAsPaid_moves_an_approved_invoice_to_paid()
    {
        var invoice = InStatus(InvoiceStatus.Approved);

        invoice.MarkAsPaid(Now);

        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(Now, invoice.PaidAt);
    }

    // ── Transizioni NON valide ────────────────────────────────────────────

    [Theory]
    [InlineData(InvoiceStatus.PendingApproval)]
    [InlineData(InvoiceStatus.Approved)]
    [InlineData(InvoiceStatus.Rejected)]
    [InlineData(InvoiceStatus.Paid)]
    public void Submit_is_only_allowed_from_received(InvoiceStatus from)
    {
        var invoice = InStatus(from);

        var ex = Assert.Throws<InvalidStateTransitionException>(invoice.Submit);

        Assert.Equal(from, ex.From);
        Assert.Equal(from, invoice.Status); // lo stato non cambia
    }

    [Theory]
    [InlineData(InvoiceStatus.Approved)]
    [InlineData(InvoiceStatus.Rejected)]
    [InlineData(InvoiceStatus.Paid)]
    public void Approve_is_not_allowed_after_a_decision(InvoiceStatus from)
    {
        var invoice = InStatus(from);

        Assert.Throws<InvalidStateTransitionException>(() => invoice.Approve("mario.rossi", Now));
        Assert.Equal(from, invoice.Status);
    }

    [Theory]
    [InlineData(InvoiceStatus.Received)]
    [InlineData(InvoiceStatus.Approved)]
    [InlineData(InvoiceStatus.Rejected)]
    [InlineData(InvoiceStatus.Paid)]
    public void Reject_is_only_allowed_from_pending_approval(InvoiceStatus from)
    {
        var invoice = InStatus(from);

        Assert.Throws<InvalidStateTransitionException>(() => invoice.Reject("mario.rossi", "motivo", Now));
        Assert.Equal(from, invoice.Status);
    }

    [Theory]
    [InlineData(InvoiceStatus.Received)]
    [InlineData(InvoiceStatus.PendingApproval)]
    [InlineData(InvoiceStatus.Rejected)]
    [InlineData(InvoiceStatus.Paid)]
    public void MarkAsPaid_is_only_allowed_from_approved(InvoiceStatus from)
    {
        var invoice = InStatus(from);

        Assert.Throws<InvalidStateTransitionException>(() => invoice.MarkAsPaid(Now));
        Assert.Equal(from, invoice.Status);
    }

    // ── Dati obbligatori ──────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Approve_requires_who_decided(string decidedBy)
    {
        var invoice = NewInvoice();

        Assert.Throws<DomainValidationException>(() => invoice.Approve(decidedBy, Now));
        Assert.Equal(InvoiceStatus.Received, invoice.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Reject_requires_a_reason(string reason)
    {
        var invoice = InStatus(InvoiceStatus.PendingApproval);

        Assert.Throws<DomainValidationException>(() => invoice.Reject("mario.rossi", reason, Now));
        Assert.Equal(InvoiceStatus.PendingApproval, invoice.Status);
    }
}
