using Invoices.Domain;

namespace Invoices.Domain.Tests;

/// <summary>Regole di creazione di una fattura con <see cref="Invoice.Receive"/>.</summary>
public sealed class InvoiceReceiveTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly IssueDate = new(2026, 11, 15);

    [Fact]
    public void Receive_normalizes_number_currency_and_amount()
    {
        var invoice = Invoice.Receive(Guid.NewGuid(), " 2026/118 ", IssueDate, "eur", 1250.004m, "robot", Now);

        Assert.Equal("2026/118", invoice.Number);
        Assert.Equal("EUR", invoice.Currency);
        Assert.Equal(1250.00m, invoice.TotalAmount);
        Assert.Equal(InvoiceStatus.Received, invoice.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Receive_uses_unknown_when_the_source_is_missing(string? source)
    {
        var invoice = Invoice.Receive(Guid.NewGuid(), "1", IssueDate, "EUR", 100m, source, Now);

        Assert.Equal("unknown", invoice.Source);
    }

    [Theory]
    [InlineData("", 100, "EUR")]
    [InlineData("1", 0, "EUR")]
    [InlineData("1", -5, "EUR")]
    [InlineData("1", 100, "EURO")]
    [InlineData("1", 100, "E1R")]
    public void Receive_rejects_invalid_data(string number, decimal amount, string currency)
    {
        Assert.Throws<DomainValidationException>(() =>
            Invoice.Receive(Guid.NewGuid(), number, IssueDate, currency, amount, "robot", Now));
    }

    [Fact]
    public void Receive_requires_a_supplier()
    {
        Assert.Throws<DomainValidationException>(() =>
            Invoice.Receive(Guid.Empty, "1", IssueDate, "EUR", 100m, "robot", Now));
    }

    [Fact]
    public void Receive_rejects_numbers_longer_than_the_database_column()
    {
        var tooLong = new string('9', Invoice.NumberMaxLength + 1);

        Assert.Throws<DomainValidationException>(() =>
            Invoice.Receive(Guid.NewGuid(), tooLong, IssueDate, "EUR", 100m, "robot", Now));
    }
}
