using Invoices.Domain;
using Microsoft.AspNetCore.Diagnostics;

namespace Invoices.Api.Errors;

internal sealed class InvalidStateTransitionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not InvalidStateTransitionException transitionException)
        {
            return false;
        }

        await TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Cambio di stato non consentito",
            detail: transitionException.Message,
            extensions: new Dictionary<string, object?>
            {
                ["code"] = "invalid-state-transition",
            }).ExecuteAsync(httpContext);

        return true;
    }
}
