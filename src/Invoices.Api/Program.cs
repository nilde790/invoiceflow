using System.Text.Json.Serialization;
using Invoices.Api.Data;
using Invoices.Api.Endpoints;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Registrazione dei servizi (Dependency Injection): tutto PRIMA di builder.Build().
builder.Services.AddOpenApi();

// Enum come testo nel JSON ("PendingApproval", non 1): il contratto non dipende dall'ordine dell'enum.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// La connection string arriva da user-secrets in sviluppo, da variabile d'ambiente in Docker
// (ConnectionStrings__Invoices): mai scritta in appsettings.json.
builder.Services.AddDbContext<InvoicesDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Invoices")));

builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

// 2. Pipeline dei middleware: l'ordine conta.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();          // specifica su /openapi/v1.json
    app.MapScalarApiReference(); // interfaccia su /scalar
}

app.UseHttpsRedirection();

// 3. Endpoint.
app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();
app.MapSupplierEndpoints();
app.MapInvoiceEndpoints();

app.Run();
