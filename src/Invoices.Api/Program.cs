using System.Text.Json.Serialization;
using Invoices.Api.Data;
using Invoices.Api.Errors;
using Invoices.Api.Features.Invoices;
using Invoices.Api.Features.Suppliers;
using Invoices.Api.Middleware;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
const string ReadinessTag = "ready";
const string ApiRoutePrefix = "/api";

// 1. Registrazione dei servizi (Dependency Injection): tutto PRIMA di builder.Build().
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes[ApiKeyMiddleware.SchemeName] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = ApiKeyMiddleware.HeaderName,
    };

    var scheme = new OpenApiSecuritySchemeReference(ApiKeyMiddleware.SchemeName, document);
    foreach (var (path, item) in document.Paths)
    {
        if (!new PathString(path).StartsWithSegments(ApiRoutePrefix) || item.Operations is null)
        {
            continue;
        }

        foreach (var operation in item.Operations.Values)
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement { [scheme] = [] });
            operation.Responses ??= new OpenApiResponses();
            operation.Responses.TryAdd("401", new OpenApiResponse
            {
                Description = "Chiave API mancante o non valida.",
            });
        }
    }

    return Task.CompletedTask;
}));
builder.Services.AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgresql", tags: [ReadinessTag]);
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields = HttpLoggingFields.RequestMethod | HttpLoggingFields.RequestPath |
        HttpLoggingFields.ResponseStatusCode;
    options.CombineLogs = true;
});

builder.Services.AddSingleton<IProblemDetailsService, CorrelationIdProblemDetailsService>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<InvalidStateTransitionHandler>();
builder.Services.AddExceptionHandler<DomainValidationHandler>();
builder.Services.AddExceptionHandler<DuplicateSupplierHandler>();
builder.Services.AddExceptionHandler<DuplicateInvoiceHandler>();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    // Enum come testo nel JSON ("PendingApproval", non 1): il contratto non dipende dall'ordine dell'enum.
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());

    // Le annotazioni dei DTO diventano regole: un campo "string" mancante o null è un 400,
    // solo i campi "string?" sono facoltativi. Senza queste due righe arriverebbe null al dominio.
    options.SerializerOptions.RespectNullableAnnotations = true;
    options.SerializerOptions.RespectRequiredConstructorParameters = true;
});

// La connection string arriva da user-secrets in sviluppo, da variabile d'ambiente in Docker
// (ConnectionStrings__Invoices): mai scritta in appsettings.json.
builder.Services.AddDbContext<InvoicesDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Invoices")));

builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

// Compose abilita le migration prima che l'API inizi ad accettare richieste.
if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<InvoicesDbContext>();
    await db.Database.MigrateAsync();
}

// 2. Pipeline dei middleware: l'ordine conta.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseHttpLogging();
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException badRequest
        ? badRequest.StatusCode
        : StatusCodes.Status500InternalServerError,
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();            // specifica su /openapi/v1.json
    app.MapScalarApiReference(); // interfaccia su /scalar
    app.MapGet("/", () => TypedResults.Redirect("/scalar")).ExcludeFromDescription();
}

app.UseHttpsRedirection();
app.UseWhen(context => context.Request.Path.StartsWithSegments(ApiRoutePrefix),
    api => api.UseMiddleware<ApiKeyMiddleware>());

// 3. Endpoint, raggruppati per feature.
app.MapHealthChecks("/health", new HealthCheckOptions
{
    // Per la liveness basta che l'API risponda, anche se PostgreSQL è indisponibile.
    Predicate = _ => false,
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(ReadinessTag),
});

app.MapSupplierEndpoints();
app.MapInvoiceEndpoints();

app.Run();

// Punto di ingresso accessibile a WebApplicationFactory nei test d'integrazione.
public partial class Program;
