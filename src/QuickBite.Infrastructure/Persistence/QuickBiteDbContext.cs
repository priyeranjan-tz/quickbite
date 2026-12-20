using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuickBite.Application.Abstractions;
using QuickBite.Domain.Common;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Exceptions;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;
using QuickBite.Infrastructure.Persistence.Configurations;

namespace QuickBite.Infrastructure.Persistence;

/// <summary>
/// EF Core implementation of the unit of work. Handlers never see this type; they see <see cref="IUnitOfWork"/>
/// and the repository ports.
/// </summary>
public class QuickBiteDbContext(DbContextOptions<QuickBiteDbContext> options, IDomainEventDispatcher? dispatcher = null)
    : DbContext(options), IUnitOfWork
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuickBiteDbContext).Assembly);

    /// <summary>
    /// Commits the transaction, then publishes the domain events the aggregates recorded. Publishing after the commit
    /// means a handler can rely on the data being saved (the order id exists) and never reacts to a rolled-back change.
    /// Database-level safety nets are translated into the domain's own exception types, so callers never see
    /// Npgsql or EF exceptions and the global exception handler can answer with 409.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var roots = ChangeTracker.Entries<IAggregateRoot>()
            .Select(entry => entry.Entity)
            .Where(root => root.DomainEvents.Count > 0)
            .ToList();
        var domainEvents = roots.SelectMany(root => root.DomainEvents).ToList();

        int saved;
        try
        {
            saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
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

        // Cleared first so the same event can never be published twice, even if a later save happens in the same scope.
        foreach (var root in roots)
            root.ClearDomainEvents();

        if (dispatcher is not null && domainEvents.Count > 0)
            await dispatcher.DispatchAsync(domainEvents, cancellationToken);

        return saved;
    }
}
