using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Invoices.Api.Tests;

public sealed class SupplierErrorTests(InvoicesApiFactory factory) : IClassFixture<InvoicesApiFactory>
{
    [Fact]
    public async Task Invalid_vat_number_returns_problem_details_with_correlation_id()
    {
        const string correlationId = "supplier-invalid-vat";
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/suppliers")
        {
            Content = JsonContent.Create(new { vatNumber = "bad", name = "Acme" }),
        };
        request.Headers.Add("X-Api-Key", InvoicesApiFactory.ApiKey);
        request.Headers.Add("X-Correlation-Id", correlationId);

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(correlationId, Assert.Single(response.Headers.GetValues("X-Correlation-Id")));

        using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var problem = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        Assert.Equal("domain-validation", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(correlationId, problem.RootElement.GetProperty("correlationId").GetString());
    }
}
