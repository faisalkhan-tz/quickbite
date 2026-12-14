using System.ComponentModel.DataAnnotations;

namespace QuickBite.Api.Common;

/// <summary>Paging query-string parameters shared by every list endpoint.</summary>
public class PagingQuery
{
    public const int MaxPageSize = 100;

    /// <summary>The highest page whose offset, (page - 1) × pageSize, still fits in an int at the largest page size.</summary>
    public const int MaxPage = int.MaxValue / MaxPageSize;

    [Range(1, MaxPage)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 20;
}
