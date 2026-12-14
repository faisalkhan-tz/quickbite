using Microsoft.EntityFrameworkCore;
using QuickBite.Api.Menu;
using QuickBite.Api.Restaurants;

namespace QuickBite.Api.Data;

public sealed class QuickBiteDbContext(DbContextOptions<QuickBiteDbContext> options) : DbContext(options)
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Dish> Dishes => Set<Dish>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuickBiteDbContext).Assembly);
    }
}
