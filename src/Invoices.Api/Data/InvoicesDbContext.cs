using Invoices.Domain;
using Microsoft.EntityFrameworkCore;

namespace Invoices.Api.Data;

/// <summary>
/// Punto d'accesso al database. Il dominio non sa nulla di EF Core: la mappatura di ogni entità
/// sta in una classe dedicata in <c>Data/Configurations</c>.
/// </summary>
public sealed class InvoicesDbContext(DbContextOptions<InvoicesDbContext> options) : DbContext(options)
{
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Invoice> Invoices => Set<Invoice>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        // Registra tutte le classi IEntityTypeConfiguration<T> di questo progetto.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InvoicesDbContext).Assembly);
}
