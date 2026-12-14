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
            IsVegetarian = request.IsVegetarian ?? false,
        };
        db.Dishes.Add(dish);
        await db.SaveChangesAsync(ct);

        return ToResponse(dish);
    }

    /// <summary>
    /// US-06: replace a dish's name, description, price and category. Orders keep their own copy of the
    /// name and price, so already-placed orders are unaffected.
    /// </summary>
    public async Task<DishResponse> UpdateAsync(int restaurantId, int dishId, DishRequest request, CancellationToken ct)
    {
        var dish = await FindAsync(restaurantId, dishId, ct);

        dish.Name = request.Name.Trim();
        dish.Description = request.Description?.Trim();
        dish.Price = request.Price!.Value;
        dish.Category = request.Category!.Value;
        dish.IsVegetarian = request.IsVegetarian ?? dish.IsVegetarian; // omitted by a Sprint 1 client: keep it
        await db.SaveChangesAsync(ct);

        return ToResponse(dish);
    }

    /// <summary>
    /// US-07: take a dish off sale or put it back. Dishes are never deleted, so past orders stay intact;
    /// an unavailable dish simply cannot be added to new orders.
    /// </summary>
    public async Task<DishResponse> SetAvailabilityAsync(int restaurantId, int dishId, bool isAvailable, CancellationToken ct)
    {
        var dish = await FindAsync(restaurantId, dishId, ct);
        dish.IsAvailable = isAvailable;
        await db.SaveChangesAsync(ct);
        return ToResponse(dish);
    }

    /// <summary>US-08: a restaurant's menu, filtered, sorted and paged.</summary>
    public async Task<PagedResult<DishResponse>> ListAsync(int restaurantId, MenuQuery query, CancellationToken ct)
    {
        // An unknown restaurant is a 404, not an empty menu.
        if (!await db.Restaurants.AnyAsync(r => r.Id == restaurantId, ct))
            throw new NotFoundException("Restaurant", restaurantId);

        var dishes = db.Dishes.AsNoTracking().Where(d => d.RestaurantId == restaurantId);

        if (query.Category is { } category)
            dishes = dishes.Where(d => d.Category == category);
        if (query.MaxPrice is { } maxPrice)
            dishes = dishes.Where(d => d.Price <= maxPrice);
        if (query.AvailableOnly)
            dishes = dishes.Where(d => d.IsAvailable);
        if (query.VegetarianOnly)
            dishes = dishes.Where(d => d.IsVegetarian);

        var descending = query.SortDir.Equals("desc", StringComparison.OrdinalIgnoreCase);
        var ordered = query.SortBy.Equals("price", StringComparison.OrdinalIgnoreCase)
            ? (descending ? dishes.OrderByDescending(d => d.Price) : dishes.OrderBy(d => d.Price))
            : (descending ? dishes.OrderByDescending(d => d.Name) : dishes.OrderBy(d => d.Name));

        // Tie-break on Id so pages are stable when sort values repeat.
        return await (descending ? ordered.ThenByDescending(d => d.Id) : ordered.ThenBy(d => d.Id))
            .Select(d => new DishResponse(
                d.Id, d.RestaurantId, d.Name, d.Description, d.Price, d.Category, d.IsAvailable, d.IsVegetarian))
            .ToPagedResultAsync(query.Page, query.PageSize, ct);
    }

    /// <summary>A tracked dish, only when it belongs to the given restaurant; otherwise 404.</summary>
    private async Task<Dish> FindAsync(int restaurantId, int dishId, CancellationToken ct) =>
        await db.Dishes.SingleOrDefaultAsync(d => d.Id == dishId && d.RestaurantId == restaurantId, ct)
        ?? throw new NotFoundException("Dish", dishId);

    /// <summary>A dish, only when it belongs to the given restaurant.</summary>
    public async Task<DishResponse> GetAsync(int restaurantId, int dishId, CancellationToken ct)
    {
        var dish = await db.Dishes.AsNoTracking()
            .SingleOrDefaultAsync(d => d.Id == dishId && d.RestaurantId == restaurantId, ct)
            ?? throw new NotFoundException("Dish", dishId);
        return ToResponse(dish);
    }

    internal static DishResponse ToResponse(Dish d) =>
        new(d.Id, d.RestaurantId, d.Name, d.Description, d.Price, d.Category, d.IsAvailable, d.IsVegetarian);
}
