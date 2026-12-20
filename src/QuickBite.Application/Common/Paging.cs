using System.ComponentModel.DataAnnotations;

namespace QuickBite.Application.Common;

/// <summary>One page of results plus the totals a client needs to render a pager.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public enum SortDirection
{
    Asc = 1,
    Desc = 2
}

/// <summary>
/// Base class for every list endpoint's query string: <c>?page=2&amp;pageSize=20</c>.
/// The <c>IQueryable</c> paging extension that applies it lives in Infrastructure, next to EF Core.
/// </summary>
public abstract class PagedQuery
{
    public const int MaxPageSize = 100;

    [Range(1, 1_000_000)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 20;
}
