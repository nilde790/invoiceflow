namespace Invoices.Domain;

/// <summary>Regole sulla partita IVA, nel formato con prefisso paese (es. IT01234567890).</summary>
public static class VatNumber
{
    public const int MinLength = 4;
    public const int MaxLength = 15;

    /// <summary>Maiuscolo e senza spazi: " it 0123 " diventa "IT0123".</summary>
    public static string Normalize(string value) =>
        string.Concat(value.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <summary>Due lettere di paese seguite da 2-13 caratteri alfanumerici.</summary>
    public static bool HasValidFormat(string normalized) =>
        normalized.Length is >= MinLength and <= MaxLength
        && char.IsAsciiLetterUpper(normalized[0])
        && char.IsAsciiLetterUpper(normalized[1])
        && normalized.Skip(2).All(char.IsAsciiLetterOrDigit);
}
