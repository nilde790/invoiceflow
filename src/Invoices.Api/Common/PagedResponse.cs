namespace Invoices.Api.Common;

/// <summary>Pagina di risultati: la forma comune a tutte le liste dell'API.</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
