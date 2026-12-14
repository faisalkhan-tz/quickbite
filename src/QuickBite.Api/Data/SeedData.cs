using Microsoft.EntityFrameworkCore;
using QuickBite.Api.Customers;
using QuickBite.Api.Menu;
using QuickBite.Api.Restaurants;

namespace QuickBite.Api.Data;

/// <summary>
/// Sample data written by the <c>SeedSampleData</c> migration so a fresh clone has something to browse and order.
/// Ids and dates are fixed (never "now") so the migration is the same every time it is generated.
/// Ids continue from <see cref="FirstGeneratedId"/>, so rows created through the API never collide with these.
/// </summary>
public static class SeedData
{
    public const int FirstGeneratedId = 1000;

    private static DateTimeOffset Utc(int month, int day, int hour) => new(2026, month, day, hour, 0, 0, TimeSpan.Zero);

    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Restaurant>().Property(r => r.Id).HasIdentityOptions(startValue: FirstGeneratedId);
        modelBuilder.Entity<Dish>().Property(d => d.Id).HasIdentityOptions(startValue: FirstGeneratedId);
        modelBuilder.Entity<Customer>().Property(c => c.Id).HasIdentityOptions(startValue: FirstGeneratedId);

        modelBuilder.Entity<Restaurant>().HasData(
            new { Id = 1, Name = "Spice Hub", City = "Pune", IsOpen = true, JoinedAt = Utc(11, 2, 9) },
            new { Id = 2, Name = "Coastal Curry House", City = "Mumbai", IsOpen = true, JoinedAt = Utc(11, 5, 10) },
            new { Id = 3, Name = "Dosa Corner", City = "Bengaluru", IsOpen = false, JoinedAt = Utc(11, 10, 8) },
            new { Id = 4, Name = "Midnight Bakes", City = "Pune", IsOpen = false, JoinedAt = Utc(11, 20, 18) });

        modelBuilder.Entity<Dish>().HasData(
            Dish(1, 1, "Paneer Tikka", "Chargrilled cottage cheese with peppers", 249m, DishCategory.Starter),
            Dish(2, 1, "Butter Chicken", "Tandoori chicken in a tomato and butter gravy", 349m, DishCategory.MainCourse),
            Dish(3, 1, "Gulab Jamun", "Two warm milk dumplings in syrup", 99m, DishCategory.Dessert),
            Dish(4, 1, "Masala Chaas", null, 49m, DishCategory.Beverage),

            Dish(5, 2, "Prawn Koliwada", "Crisp fried prawns, Mumbai style", 329m, DishCategory.Starter),
            Dish(6, 2, "Fish Curry Rice", "Kokum and coconut curry with steamed rice", 299m, DishCategory.MainCourse),
            Dish(7, 2, "Kulfi", "Pistachio kulfi on a stick", 89m, DishCategory.Dessert),
            Dish(8, 2, "Sol Kadhi", "Kokum and coconut milk cooler", 79m, DishCategory.Beverage, isAvailable: false),

            Dish(9, 3, "Medu Vada", "Two lentil doughnuts with chutney", 89m, DishCategory.Starter),
            Dish(10, 3, "Masala Dosa", "Crisp dosa with spiced potato filling", 139m, DishCategory.MainCourse),
            Dish(11, 3, "Kesari Bath", null, 69m, DishCategory.Dessert),
            Dish(12, 3, "Filter Coffee", null, 49m, DishCategory.Beverage),

            Dish(13, 4, "Garlic Bread", "Cheesy garlic bread, four slices", 149m, DishCategory.Starter),
            Dish(14, 4, "Veg Lasagne", "Baked layers of pasta, vegetables and cheese", 289m, DishCategory.MainCourse),
            Dish(15, 4, "Chocolate Brownie", "With a scoop of vanilla ice cream", 179m, DishCategory.Dessert),
            Dish(16, 4, "Cold Coffee", null, 129m, DishCategory.Beverage));

        modelBuilder.Entity<Customer>().HasData(
            Customer(1, "Asha Rao", "asha.rao@example.com", "9876543210", Utc(12, 1, 11)),
            Customer(2, "Rohan Mehta", "rohan.mehta@example.com", "9822012345", Utc(12, 3, 15)),
            Customer(3, "Priya Nair", "priya.nair@example.com", "9900112233", Utc(12, 7, 19)));
    }

    private static object Dish(
        int id, int restaurantId, string name, string? description, decimal price, DishCategory category,
        bool isAvailable = true) =>
        new { Id = id, RestaurantId = restaurantId, Name = name, Description = description, Price = price,
              Category = category, IsAvailable = isAvailable,
              // Sprint 2 (US-15): sample dishes predate the flag, so like every Sprint 1 dish they are not vegetarian.
              IsVegetarian = false };

    private static object Customer(int id, string fullName, string email, string phone, DateTimeOffset joinedAt) =>
        new { Id = id, FullName = fullName, Email = email, NormalizedEmail = Customers.Customer.Normalize(email),
              Phone = phone, JoinedAt = joinedAt };
}
