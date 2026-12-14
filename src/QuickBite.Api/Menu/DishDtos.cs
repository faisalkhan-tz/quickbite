using System.ComponentModel.DataAnnotations;
using QuickBite.Api.Common;

namespace QuickBite.Api.Menu;

/// <summary>US-05 / US-06: the fields of a dish a restaurant manager can set.</summary>
public sealed record DishRequest(
    [Required, MaxLength(100)] string Name,
    [MaxLength(500)] string? Description,
    [Required, Range(typeof(decimal), "0.01", "10000", ParseLimitsInInvariantCulture = true), TwoDecimalPlaces] decimal? Price,
    [Required] DishCategory? Category);

/// <summary>US-07: put the dish on sale (true) or take it off sale (false).</summary>
public sealed record SetDishAvailabilityRequest([Required] bool? IsAvailable);

public sealed record DishResponse(
    int Id, int RestaurantId, string Name, string? Description, decimal Price, DishCategory Category, bool IsAvailable);
