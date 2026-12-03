using Invoices.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Registrazione dei servizi (Dependency Injection): tutto PRIMA di builder.Build().
builder.Services.AddOpenApi();

// La connection string arriva da user-secrets in sviluppo, da variabile d'ambiente in Docker
// (ConnectionStrings__Invoices): mai scritta in appsettings.json.
builder.Services.AddDbContext<InvoicesDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Invoices")));

builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

// 2. Pipeline dei middleware: l'ordine conta.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // specifica su /openapi/v1.json
}

app.UseHttpsRedirection();

// 3. Endpoint.
app.MapGet("/", () => "InvoiceFlow - Invoices.Api");

app.Run();
