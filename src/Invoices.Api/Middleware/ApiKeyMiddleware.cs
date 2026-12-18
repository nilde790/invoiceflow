using System.Security.Cryptography;
using System.Text;

namespace Invoices.Api.Middleware;

internal sealed class ApiKeyMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public const string HeaderName = "X-Api-Key";
    public const string SchemeName = "ApiKey";

    public Task InvokeAsync(HttpContext context)
    {
        var expectedKey = configuration["Authentication:ApiKey"];
        if (!string.IsNullOrWhiteSpace(expectedKey) &&
            context.Request.Headers.TryGetValue(HeaderName, out var values) &&
            values.Count == 1 && values[0] is { Length: > 0 } key &&
            CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(expectedKey)))
        {
            return next(context);
        }

        context.Response.Headers.WWWAuthenticate = SchemeName;
        return TypedResults.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "Chiave API mancante o non valida",
            extensions: new Dictionary<string, object?> { ["code"] = "invalid-api-key" })
            .ExecuteAsync(context);
    }
}
