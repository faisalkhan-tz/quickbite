using QuickBite.Api.Restaurants;

namespace QuickBite.Api.Menu;

/// <summary>A dish on one restaurant's menu. Dishes are never deleted, so past orders that include them stay intact.</summary>
public sealed class Dish
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;
    public required string Name { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public DishCategory Category { get; set; }
    public bool IsAvailable { get; set; } = true;
}
