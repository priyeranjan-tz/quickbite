using Microsoft.EntityFrameworkCore;
using QuickBite.Domain.Entities;

namespace QuickBite.Application.Abstractions;

/// <summary>
/// What the application layer needs from the database. The EF Core implementation lives in
/// Infrastructure, so services never reference Npgsql or migrations.
/// </summary>
public interface IQuickBiteDbContext
{
    DbSet<Restaurant> Restaurants { get; }
    DbSet<Dish> Dishes { get; }
    DbSet<Customer> Customers { get; }
    DbSet<Order> Orders { get; }

    /// <summary>Unique-index and concurrent-update failures surface as <c>ConflictException</c>.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
