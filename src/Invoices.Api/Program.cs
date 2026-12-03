var builder = WebApplication.CreateBuilder(args);

// 1. Registrazione dei servizi (Dependency Injection): tutto PRIMA di builder.Build().
builder.Services.AddOpenApi();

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
