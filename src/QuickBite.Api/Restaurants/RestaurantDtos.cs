using System.ComponentModel.DataAnnotations;

namespace QuickBite.Api.Restaurants;

public sealed record CreateRestaurantRequest(
    [Required, MaxLength(100)] string Name,
    [Required, MaxLength(100)] string City);

public sealed record RestaurantResponse(
    int Id, string Name, string City, bool IsOpen, DateTimeOffset JoinedAt, int AvailableDishCount);
