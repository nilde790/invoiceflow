using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Invoices.Api.Tests;

public class InvoicesApiFactory : WebApplicationFactory<Program>
{
    internal const string ApiKey = "invoiceflow-integration-test";

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Production);
        builder.UseContentRoot(AppContext.BaseDirectory);
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Authentication:ApiKey"] = ApiKey,
                ["ConnectionStrings:Invoices"] = null,
                ["Database:ApplyMigrationsOnStartup"] = "false",
            }));
    }
}
