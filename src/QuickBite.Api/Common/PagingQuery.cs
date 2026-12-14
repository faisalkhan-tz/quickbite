using System.ComponentModel.DataAnnotations;

namespace QuickBite.Api.Common;

/// <summary>Paging query-string parameters shared by every list endpoint.</summary>
public class PagingQuery
{
    public const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 20;
}
