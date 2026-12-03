using Invoices.Domain;

namespace Invoices.Domain.Tests;

/// <summary>Regole di creazione di fatture e fornitori (già implementate).</summary>
public sealed class InvoiceReceiveTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Receive_normalizes_currency_and_rounds_the_amount()
    {
        var invoice = Invoice.Receive(Guid.NewGuid(), " 2026/118 ", new DateOnly(2026, 11, 15), "eur", 1250.004m, "robot", Now);

        Assert.Equal("2026/118", invoice.Number);
        Assert.Equal("EUR", invoice.Currency);
        Assert.Equal(1250.00m, invoice.TotalAmount);
    }

    [Theory]
    [InlineData("", 100, "EUR")]
    [InlineData("1", 0, "EUR")]
    [InlineData("1", -5, "EUR")]
    [InlineData("1", 100, "EURO")]
    public void Receive_rejects_invalid_data(string number, decimal amount, string currency)
    {
        Assert.Throws<DomainValidationException>(() =>
            Invoice.Receive(Guid.NewGuid(), number, new DateOnly(2026, 11, 15), currency, amount, "robot", Now));
    }

    [Theory]
    [InlineData(" it01234567890 ", "IT01234567890")]
    [InlineData("de 123 456 789", "DE123456789")]
    public void Supplier_vat_number_is_normalized(string input, string expected)
    {
        Assert.Equal(expected, new Supplier(input, "Acme", Now).VatNumber);
    }

    [Theory]
    [InlineData("01234567890")]   // manca il prefisso paese
    [InlineData("IT")]
    [InlineData("IT0123-4567")]
    public void Supplier_rejects_malformed_vat_numbers(string input)
    {
        Assert.Throws<DomainValidationException>(() => new Supplier(input, "Acme", Now));
    }
}
