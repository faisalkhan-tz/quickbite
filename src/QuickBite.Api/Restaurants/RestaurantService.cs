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
            JoinedAt = clock.GetUtcNowForStorage(),
        };
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync(ct);

        return ToResponse(restaurant, availableDishCount: 0);
    }

    /// <summary>
    /// US-04: open or close the restaurant. Closing only blocks new orders; orders already placed are unaffected.
    /// </summary>
    public async Task<RestaurantResponse> SetOpenAsync(int id, bool isOpen, CancellationToken ct)
    {
        var updated = await db.Restaurants
            .Where(r => r.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsOpen, isOpen), ct);
        if (updated == 0)
            throw new NotFoundException("Restaurant", id);

        return await GetAsync(id, ct);
    }

    /// <summary>US-03: a restaurant's details, with the number of dishes currently available (one query).</summary>
    public async Task<RestaurantResponse> GetAsync(int id, CancellationToken ct) =>
        await db.Restaurants.AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RestaurantResponse(
                r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt, r.Dishes.Count(d => d.IsAvailable)))
            .SingleOrDefaultAsync(ct)
        ?? throw new NotFoundException("Restaurant", id);

    public Task<PagedResult<RestaurantSummary>> ListAsync(RestaurantListQuery query, CancellationToken ct)
    {
        var restaurants = db.Restaurants.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.City))
        {
            // Case-insensitive exact match. Deliberately not ILIKE, which would treat % and _ as wildcards.
            var city = query.City.Trim().ToLower();
            restaurants = restaurants.Where(r => r.City.ToLower() == city);
        }
        if (query.IsOpen is { } isOpen)
            restaurants = restaurants.Where(r => r.IsOpen == isOpen);

        var descending = query.SortDir.Equals("desc", StringComparison.OrdinalIgnoreCase);
        var ordered = query.SortBy.Equals("joinedAt", StringComparison.OrdinalIgnoreCase)
            ? (descending ? restaurants.OrderByDescending(r => r.JoinedAt) : restaurants.OrderBy(r => r.JoinedAt))
            : (descending ? restaurants.OrderByDescending(r => r.Name) : restaurants.OrderBy(r => r.Name));

        // Tie-break on Id so pages are stable when sort values repeat.
        return (descending ? ordered.ThenByDescending(r => r.Id) : ordered.ThenBy(r => r.Id))
            .Select(r => new RestaurantSummary(r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt))
            .ToPagedResultAsync(query.Page, query.PageSize, ct);
    }

    private static RestaurantResponse ToResponse(Restaurant r, int availableDishCount) =>
        new(r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt, availableDishCount);
}
