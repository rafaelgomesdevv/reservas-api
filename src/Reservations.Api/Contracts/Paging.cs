using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Reservations.Api.Contracts;

/// <remarks>Do not name an action parameter "page": model binding would take ?page= for a prefix and ignore it.</remarks>
public record PageRequest
{
    [Range(1, 100_000)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

public record PagedResponse<T>(List<T> Items, int Page, int PageSize, int Total);

public static class PagingExtensions
{
    /// <summary>The query must be ordered by something unique, or pages may repeat and skip rows.</summary>
    public static async Task<PagedResponse<T>> ToPageAsync<T>(this IQueryable<T> query, PageRequest paging, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await query.Skip((paging.Page - 1) * paging.PageSize).Take(paging.PageSize).ToListAsync(ct);
        return new PagedResponse<T>(items, paging.Page, paging.PageSize, total);
    }
}
