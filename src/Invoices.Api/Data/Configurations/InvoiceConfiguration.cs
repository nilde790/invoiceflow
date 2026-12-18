using Invoices.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invoices.Api.Data.Configurations;

/// <summary>Mappatura di <see cref="Invoice"/> sulla tabella Invoices.</summary>
internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public const string SupplierNumberIndexName = "IX_Invoices_SupplierId_Number";

    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.Number).HasMaxLength(Invoice.NumberMaxLength).IsRequired();
        builder.Property(i => i.Currency).HasMaxLength(Invoice.CurrencyLength).IsFixedLength().IsRequired();
        builder.Property(i => i.TotalAmount).HasPrecision(18, 2);
        builder.Property(i => i.Source).HasMaxLength(Invoice.SourceMaxLength).IsRequired();
        builder.Property(i => i.DecidedBy).HasMaxLength(Invoice.DecidedByMaxLength);
        builder.Property(i => i.RejectionReason).HasMaxLength(Invoice.RejectionReasonMaxLength);

        // Stato salvato come testo ("PendingApproval"): leggibile in Adminer e stabile se l'enum viene riordinato.
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);

        builder.HasOne<Supplier>()
            .WithMany()
            .HasForeignKey(i => i.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        // La regola "stessa fattura dello stesso fornitore una volta sola" la garantisce il DATABASE,
        // non un controllo in C#: due richieste concorrenti non possono superarlo entrambe.
        builder.HasIndex(i => new { i.SupplierId, i.Number }).IsUnique().HasDatabaseName(SupplierNumberIndexName);
        builder.HasIndex(i => i.Status);
    }
}
