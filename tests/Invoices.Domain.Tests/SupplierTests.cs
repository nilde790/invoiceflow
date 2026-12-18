using Invoices.Domain;

namespace Invoices.Domain.Tests;

/// <summary>Regole di creazione di un fornitore e formato della partita IVA.</summary>
public sealed class SupplierTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(" it01234567890 ", "IT01234567890")]
    [InlineData("de 123 456 789", "DE123456789")]
    public void Vat_number_is_normalized(string input, string expected)
    {
        Assert.Equal(expected, new Supplier(input, "Acme", Now).VatNumber);
    }

    [Theory]
    [InlineData("01234567890")]   // manca il prefisso paese
    [InlineData("IT")]            // troppo corta
    [InlineData("IT0123-4567")]   // carattere non alfanumerico
    [InlineData("IT0123456789012345")] // troppo lunga
    public void Malformed_vat_numbers_are_rejected(string input)
    {
        Assert.Throws<DomainValidationException>(() => new Supplier(input, "Acme", Now));
    }

    [Fact]
    public void Name_is_trimmed()
    {
        Assert.Equal("Acme S.r.l.", new Supplier("IT01234567890", "  Acme S.r.l. ", Now).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Name_is_required(string name)
    {
        Assert.Throws<DomainValidationException>(() => new Supplier("IT01234567890", name, Now));
    }

    [Fact]
    public void Name_longer_than_the_database_column_is_rejected()
    {
        var tooLong = new string('A', Supplier.NameMaxLength + 1);

        Assert.Throws<DomainValidationException>(() => new Supplier("IT01234567890", tooLong, Now));
    }
}
