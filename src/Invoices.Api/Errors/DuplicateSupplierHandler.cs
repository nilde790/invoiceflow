using Invoices.Api.Data.Configurations;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Invoices.Api.Errors;

internal sealed class DuplicateSupplierHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateException saveError ||
            saveError.InnerException is not PostgresException postgresError ||
            postgresError.SqlState != PostgresErrorCodes.UniqueViolation ||
            postgresError.ConstraintName != SupplierConfiguration.VatNumberIndexName)
        {
            return false;
        }

        await TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Fornitore già registrato",
            detail: "Esiste già un fornitore con la stessa partita IVA.",
            extensions: new Dictionary<string, object?>
            {
                ["code"] = "duplicate-supplier",
            }).ExecuteAsync(httpContext);

        return true;
    }
}
