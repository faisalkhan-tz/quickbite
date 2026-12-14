using Microsoft.EntityFrameworkCore;
using QuickBite.Api.Common;
using QuickBite.Api.Data;

namespace QuickBite.Api.Restaurants;

public sealed class RestaurantService(QuickBiteDbContext db, TimeProvider clock)
{
    public async Task<RestaurantResponse> CreateAsync(CreateRestaurantRequest request, CancellationToken ct)
    {
        var restaurant = new Restaurant
        {
            Name = request.Name.Trim(),
            City = request.City.Trim(),
            IsOpen = false,
            JoinedAt = clock.GetUtcNow(),
        };
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync(ct);

        return ToResponse(restaurant, availableDishCount: 0);
    }

    public async Task<RestaurantResponse> GetAsync(int id, CancellationToken ct)
    {
        var restaurant = await db.Restaurants.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("Restaurant", id);

        // Dishes arrive with US-05; until then a restaurant has no available dishes.
        return ToResponse(restaurant, availableDishCount: 0);
    }

    private static RestaurantResponse ToResponse(Restaurant r, int availableDishCount) =>
        new(r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt, availableDishCount);
}
