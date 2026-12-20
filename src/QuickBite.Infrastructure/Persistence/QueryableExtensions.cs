using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Common;

namespace QuickBite.Infrastructure.Persistence;

/// <summary>
/// The one paging implementation every list query goes through. It lives here, not in Application,
/// because it needs EF Core's async operators.
/// </summary>
public static class QueryableExtensions
{
    /// <summary>
    /// Runs a count and a single page query. The source must already have a deterministic
    /// ORDER BY, otherwise the database is free to return rows in a different order on each page.
    /// </summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> source, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        var totalCount = await source.CountAsync(cancellationToken);
        var items = await source
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, page, pageSize, totalCount);
    }

    /// <summary>Convenience overload taking the query object directly.</summary>
    public static Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> source, PagedQuery query, CancellationToken cancellationToken = default)
        => source.ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);

    /// <summary>Order by a key in the requested direction, then by id so paging is stable.</summary>
    public static IOrderedQueryable<T> OrderByDirection<T, TKey>(
        this IQueryable<T> source, Expression<Func<T, TKey>> key, SortDirection direction)
        => direction == SortDirection.Desc ? source.OrderByDescending(key) : source.OrderBy(key);

    public static IOrderedQueryable<T> ThenByDirection<T, TKey>(
        this IOrderedQueryable<T> source, Expression<Func<T, TKey>> key, SortDirection direction)
        => direction == SortDirection.Desc ? source.ThenByDescending(key) : source.ThenBy(key);
}
