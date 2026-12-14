using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickBite.Api.Customers;

namespace QuickBite.Api.Data.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public const string UniqueEmailIndex = "IX_Customers_NormalizedEmail";

    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.Property(c => c.FullName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(254).IsRequired();
        builder.Property(c => c.NormalizedEmail).HasMaxLength(254).IsRequired();
        builder.Property(c => c.Phone).HasMaxLength(10).IsFixedLength().IsRequired();

        builder.HasIndex(c => c.NormalizedEmail).IsUnique().HasDatabaseName(UniqueEmailIndex);
    }
}
