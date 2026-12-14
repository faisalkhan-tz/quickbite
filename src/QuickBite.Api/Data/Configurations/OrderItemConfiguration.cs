using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Api.Menu;
using QuickBite.Api.Orders;

namespace QuickBite.Api.Data.Configurations;

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.Property(i => i.DishName).HasMaxLength(100).IsRequired();
        builder.Property(i => i.UnitPrice).HasPrecision(10, 2);
        builder.Property(i => i.LineTotal).HasPrecision(10, 2);

        // Keeps the link to the dish for reference; the name and price above are the record of what was charged.
        builder.HasOne<Dish>().WithMany().HasForeignKey(i => i.DishId).OnDelete(DeleteBehavior.Restrict);
    }
}
