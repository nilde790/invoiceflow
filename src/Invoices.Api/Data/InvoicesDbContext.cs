using Invoices.Domain;
using Microsoft.EntityFrameworkCore;

namespace Invoices.Api.Data;

/// <summary>
/// Mappa le entità del dominio sulle tabelle PostgreSQL. Il dominio non sa nulla di EF Core:
/// tutta la configurazione di persistenza sta qui (Fluent API), non in attributi sulle entità.
/// </summary>
public sealed class InvoicesDbContext(DbContextOptions<InvoicesDbContext> options) : DbContext(options)
{
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Invoice> Invoices => Set<Invoice>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Supplier>(supplier =>
        {
            supplier.HasKey(s => s.Id);
            supplier.Property(s => s.Id).ValueGeneratedNever(); // Guid v7 generato dal dominio
            supplier.Property(s => s.VatNumber).HasMaxLength(15).IsRequired();
            supplier.Property(s => s.Name).HasMaxLength(200).IsRequired();
            supplier.HasIndex(s => s.VatNumber).IsUnique();
        });

        modelBuilder.Entity<Invoice>(invoice =>
        {
            invoice.HasKey(i => i.Id);
            invoice.Property(i => i.Id).ValueGeneratedNever();

            invoice.Property(i => i.Number).HasMaxLength(50).IsRequired();
            invoice.Property(i => i.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
            invoice.Property(i => i.TotalAmount).HasPrecision(18, 2);
            invoice.Property(i => i.Source).HasMaxLength(50).IsRequired();
            invoice.Property(i => i.DecidedBy).HasMaxLength(100);
            invoice.Property(i => i.RejectionReason).HasMaxLength(500);

            // Stato salvato come testo ("PendingApproval"), leggibile in Adminer e stabile se l'enum viene riordinato.
            invoice.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);

            invoice.HasOne<Supplier>()
                .WithMany()
                .HasForeignKey(i => i.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);

            // La regola "stessa fattura dello stesso fornitore una volta sola" la garantisce il DATABASE,
            // non un controllo in C#: due richieste concorrenti non possono superarlo entrambe.
            invoice.HasIndex(i => new { i.SupplierId, i.Number }).IsUnique();
            invoice.HasIndex(i => i.Status);
        });
    }
}
