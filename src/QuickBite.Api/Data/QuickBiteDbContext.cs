using Microsoft.EntityFrameworkCore;
using QuickBite.Api.Customers;
using QuickBite.Api.Menu;
using QuickBite.Api.Orders;
using QuickBite.Api.Restaurants;

namespace QuickBite.Api.Data;

public sealed class QuickBiteDbContext(DbContextOptions<QuickBiteDbContext> options) : DbContext(options)
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuickBiteDbContext).Assembly);
        SeedData.Apply(modelBuilder);
    }
}
