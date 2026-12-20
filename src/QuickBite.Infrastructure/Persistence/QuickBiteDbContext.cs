using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuickBite.Application.Abstractions;
using QuickBite.Domain.Entities;
using QuickBite.Domain.Exceptions;
using QuickBite.Infrastructure.Persistence.Configurations;

namespace QuickBite.Infrastructure.Persistence;

public class QuickBiteDbContext(DbContextOptions<QuickBiteDbContext> options)
    : DbContext(options), IQuickBiteDbContext
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuickBiteDbContext).Assembly);

    /// <summary>
    /// Database-level safety nets are translated into the domain's own exception types, so callers never see
    /// Npgsql or EF exceptions and the global exception handler can answer with 409.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Two requests changed the same row at once (e.g. the manager starts preparing while the customer cancels).
            throw new ConflictException(
                "The record was changed by another request at the same time. Please reload it and try again.",
                "concurrent_update");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
        {
            throw pg.ConstraintName == CustomerConfiguration.UniqueEmailIndex
                ? new ConflictException("A customer with this email address already exists.", "duplicate_email")
                : new ConflictException("A record with the same unique value already exists.", "duplicate_value");
        }
    }
}

