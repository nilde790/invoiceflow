using Invoices.Api.Data;
using Invoices.Api.Data.Configurations;
using Invoices.Api.Features.Invoices;
using Invoices.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Invoices.Api.Errors;

internal sealed class DuplicateInvoiceHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateException saveError ||
            saveError.InnerException is not PostgresException postgresError ||
            postgresError.SqlState != PostgresErrorCodes.UniqueViolation ||
            postgresError.ConstraintName != InvoiceConfiguration.SupplierNumberIndexName)
        {
            return false;
        }

        var extensions = new Dictionary<string, object?> { ["code"] = "duplicate-invoice" };
        var detail = "Esiste già una fattura con lo stesso numero per questo fornitore.";

        if (saveError.Entries.Count == 1 && saveError.Entries[0].Entity is Invoice attemptedInvoice)
        {
            var db = httpContext.RequestServices.GetRequiredService<InvoicesDbContext>();
            var existingInvoice = await InvoiceQueries.FindResponseByNumberAsync(
                db, attemptedInvoice.SupplierId, attemptedInvoice.Number, cancellationToken);

            if (existingInvoice is not null)
            {
                extensions["existingInvoiceId"] = existingInvoice.Id;
                detail = $"Esiste già la fattura {existingInvoice.Number} del fornitore {existingInvoice.SupplierVatNumber}.";
            }
        }

        await TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Fattura già registrata",
            detail: detail,
            instance: httpContext.Request.Path.Value,
            extensions: extensions).ExecuteAsync(httpContext);

        return true;
    }
}
