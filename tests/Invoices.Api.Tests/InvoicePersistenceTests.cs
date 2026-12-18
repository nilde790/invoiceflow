using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Invoices.Api.Data;
using Invoices.Api.Features.Invoices.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invoices.Api.Tests;

[Trait("Dependency", "Docker")]
public sealed class InvoicePersistenceTests(PostgresInvoicesApiFactory factory) : IClassFixture<PostgresInvoicesApiFactory>
{
    [Fact]
    public async Task Duplicate_invoice_returns_the_existing_invoice_id()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateAuthorizedClient();
        var invoice = new CreateInvoiceRequest("IT01234567890", "2026/118", new DateOnly(2026, 11, 15), "EUR", 1250.00m);
        var createdId = await RegisterInvoiceAsync(client, invoice, cancellationToken);

        using var duplicate = await client.PostAsJsonAsync("/api/invoices", invoice, cancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var problem = await duplicate.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("duplicate-invoice", problem.GetProperty("code").GetString());
        Assert.Equal(createdId, problem.GetProperty("existingInvoiceId").GetGuid());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoicesDbContext>();
        Assert.Equal(1, await db.Invoices.CountAsync(saved => saved.Number == invoice.Number, cancellationToken));
    }

    [Fact]
    public async Task Paying_a_received_invoice_returns_conflict_and_keeps_its_status()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateAuthorizedClient();
        var invoice = new CreateInvoiceRequest("IT09876543210", "2026/119", new DateOnly(2026, 11, 16), "EUR", 900.00m);
        var createdId = await RegisterInvoiceAsync(client, invoice, cancellationToken);

        using var payment = await client.PostAsync($"/api/invoices/{createdId}/pay", null, cancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, payment.StatusCode);
        var problem = await payment.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("invalid-state-transition", problem.GetProperty("code").GetString());

        using var persisted = await client.GetAsync($"/api/invoices/{createdId}", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, persisted.StatusCode);
        var body = await persisted.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("Received", body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("paidAt").ValueKind);
    }

    private static async Task<Guid> RegisterInvoiceAsync(HttpClient client, CreateInvoiceRequest invoice,
        CancellationToken cancellationToken)
    {
        using var supplier = await client.PostAsJsonAsync("/api/suppliers",
            new { vatNumber = invoice.SupplierVatNumber, name = "Acme" }, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, supplier.StatusCode);

        using var created = await client.PostAsJsonAsync("/api/invoices", invoice, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return body.GetProperty("id").GetGuid();
    }
}
