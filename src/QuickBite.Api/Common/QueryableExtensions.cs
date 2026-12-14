using Microsoft.EntityFrameworkCore;

namespace QuickBite.Api.Common;

public static class QueryableExtensions
{
    /// <summary>
    /// Counts the matching rows and fetches one page of them. The query must already be ordered,
    /// otherwise pages are not stable.
    /// </summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, int page, int pageSize, CancellationToken ct)
    {
        var totalCount = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return PagedResult<T>.Create(items, page, pageSize, totalCount);
    }
}
