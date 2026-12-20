using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Abstractions;
using QuickBite.Domain.Entities;

namespace QuickBite.Infrastructure.Persistence;

public class QuickBiteDbContext(DbContextOptions<QuickBiteDbContext> options)
    : DbContext(options), IQuickBiteDbContext
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Dish> Dishes => Set<Dish>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuickBiteDbContext).Assembly);
}
