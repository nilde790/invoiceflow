namespace Invoices.Api.Errors;

internal sealed class CorrelationIdProblemDetailsService(IEnumerable<IProblemDetailsWriter> writers)
    : IProblemDetailsService
{
    public async ValueTask WriteAsync(ProblemDetailsContext context)
    {
        if (!await TryWriteAsync(context))
        {
            throw new InvalidOperationException("Nessun writer registrato può scrivere questa risposta Problem Details.");
        }
    }

    public async ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
    {
        // Anche la serializzazione di ripiego dei risultati HTTP usa questo oggetto.
        context.ProblemDetails.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;

        var writer = writers.FirstOrDefault(writer => writer.CanWrite(context));
        if (writer is null)
        {
            return false;
        }

        await writer.WriteAsync(context);
        return true;
    }
}
