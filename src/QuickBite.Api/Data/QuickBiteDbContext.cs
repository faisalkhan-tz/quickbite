using Microsoft.EntityFrameworkCore;

namespace QuickBite.Api.Data;

public sealed class QuickBiteDbContext(DbContextOptions<QuickBiteDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuickBiteDbContext).Assembly);
    }
}
