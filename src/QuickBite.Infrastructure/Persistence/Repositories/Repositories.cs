using Microsoft.EntityFrameworkCore;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Infrastructure.Persistence.Repositories;

// Repository adapters: they implement the ports the Domain defined. Aggregates come back tracked, so there is no
// Update method; changes are saved when the use case calls IUnitOfWork.SaveChangesAsync.

internal sealed class RestaurantRepository(QuickBiteDbContext db) : IRestaurantRepository
{
    public Task<Restaurant?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => db.Restaurants.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
        => db.Restaurants.AnyAsync(r => r.Id == id, cancellationToken);

    public void Add(Restaurant restaurant) => db.Restaurants.Add(restaurant);
}

internal sealed class DishRepository(QuickBiteDbContext db) : IDishRepository
{
    public Task<Dish?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => db.Dishes.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Dish>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default)
    {
        var wanted = ids.ToList();
        return await db.Dishes.Where(d => wanted.Contains(d.Id)).ToListAsync(cancellationToken);
    }

    public void Add(Dish dish) => db.Dishes.Add(dish);
}

internal sealed class CustomerRepository(QuickBiteDbContext db) : ICustomerRepository
{
    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
        => db.Customers.AnyAsync(c => c.Id == id, cancellationToken);

    public Task<bool> EmailExistsAsync(Email email, CancellationToken cancellationToken = default)
    {
        var normalized = email.Normalized;
        return db.Customers.AnyAsync(c => c.EmailNormalized == normalized, cancellationToken);
    }

    public void Add(Customer customer) => db.Customers.Add(customer);
}

internal sealed class OrderRepository(QuickBiteDbContext db) : IOrderRepository
{
    public Task<Order?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => db.Orders.Include(o => o.Items).SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    public void Add(Order order) => db.Orders.Add(order);
}
