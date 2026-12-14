using Microsoft.EntityFrameworkCore;
using QuickBite.Api.Common;
using QuickBite.Api.Data;

namespace QuickBite.Api.Menu;

public sealed class DishService(QuickBiteDbContext db)
{
    /// <summary>US-05: add a dish to a restaurant's menu. New dishes are available.</summary>
    public async Task<DishResponse> AddAsync(int restaurantId, DishRequest request, CancellationToken ct)
    {
        if (!await db.Restaurants.AnyAsync(r => r.Id == restaurantId, ct))
            throw new NotFoundException("Restaurant", restaurantId);

        var dish = new Dish
        {
            RestaurantId = restaurantId,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            Price = request.Price!.Value,
            Category = request.Category!.Value,
            IsAvailable = true,
        };
        db.Dishes.Add(dish);
        await db.SaveChangesAsync(ct);

        return ToResponse(dish);
    }

    /// <summary>A dish, only when it belongs to the given restaurant.</summary>
    public async Task<DishResponse> GetAsync(int restaurantId, int dishId, CancellationToken ct)
    {
        var dish = await db.Dishes.AsNoTracking()
            .SingleOrDefaultAsync(d => d.Id == dishId && d.RestaurantId == restaurantId, ct)
            ?? throw new NotFoundException("Dish", dishId);
        return ToResponse(dish);
    }

    internal static DishResponse ToResponse(Dish d) =>
        new(d.Id, d.RestaurantId, d.Name, d.Description, d.Price, d.Category, d.IsAvailable);
}
