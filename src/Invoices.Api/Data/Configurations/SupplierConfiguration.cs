using Invoices.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Invoices.Api.Data.Configurations;

/// <summary>Mappatura di <see cref="Supplier"/> sulla tabella Suppliers.</summary>
internal sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public const string VatNumberIndexName = "IX_Suppliers_VatNumber";

    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever(); // Guid v7 generato dal dominio

        // Le lunghezze vengono dal dominio: una sola fonte di verità per C# e database.
        builder.Property(s => s.VatNumber).HasMaxLength(VatNumber.MaxLength).IsRequired();
        builder.Property(s => s.Name).HasMaxLength(Supplier.NameMaxLength).IsRequired();

        builder.HasIndex(s => s.VatNumber).IsUnique().HasDatabaseName(VatNumberIndexName);
    }
}
