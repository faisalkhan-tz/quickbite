using QuickBite.Api.Common;
using System.ComponentModel.DataAnnotations;

namespace QuickBite.Api.Restaurants;

public sealed record CreateRestaurantRequest(
    [Required, MaxLength(100)] string Name,
    [Required, MaxLength(100)] string City);

public sealed record RestaurantResponse(
    int Id, string Name, string City, bool IsOpen, DateTimeOffset JoinedAt, int AvailableDishCount);

public sealed record RestaurantSummary(int Id, string Name, string City, bool IsOpen, DateTimeOffset JoinedAt);

/// <summary>US-02 query string: optional filters, sorting and paging.</summary>
public sealed class RestaurantListQuery : PagingQuery
{
    public string? City { get; init; }

    public bool? IsOpen { get; init; }

    [AllowedValuesIgnoreCase("name", "joinedAt")]
    public string SortBy { get; init; } = "name";

    [AllowedValuesIgnoreCase("asc", "desc")]
    public string SortDir { get; init; } = "asc";
}
