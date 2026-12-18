using Invoices.Domain;
using Microsoft.AspNetCore.Diagnostics;

namespace Invoices.Api.Errors;

internal sealed class DomainValidationHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainValidationException validationException)
        {
            return false;
        }

        await TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Dati non validi",
            detail: validationException.Message,
            extensions: new Dictionary<string, object?>
            {
                ["code"] = "domain-validation",
            }).ExecuteAsync(httpContext);

        return true;
    }
}
