using QuickBite.Application.Abstractions;
using QuickBite.Application.Common;
using QuickBite.Application.Customers;
using QuickBite.Application.Menu;
using QuickBite.Application.Orders;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Common;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.UnitTests;

// Hand-written fakes of the ports the Domain and Application layers define. Because handlers only know the ports,
// a use case can be tested with no database, no EF Core and no web server at all.
// What the fakes cannot prove (SQL translation, constraints, concurrency) is covered by the integration tests.

/// <summary>The "database": what has been committed, plus what repositories have queued for the next commit.</summary>
internal sealed class FakeStore
{
    private readonly Dictionary<Type, int> _lastIds = [];
    private readonly List<object> _queued = [];

    public List<Restaurant> Restaurants { get; } = [];
    public List<Dish> Dishes { get; } = [];
    public List<Customer> Customers { get; } = [];
    public List<Order> Orders { get; } = [];

    public IEnumerable<IAggregateRoot> AllAggregates
        => Restaurants.Cast<IAggregateRoot>().Concat(Dishes).Concat(Customers).Concat(Orders);

    /// <summary>Arrange helper: put an aggregate straight into the store as if it had been saved earlier.</summary>
    public T Seed<T>(T aggregate) where T : class
    {
        Queue(aggregate);
        Commit();
        return aggregate;
    }

    public void Queue(object aggregate) => _queued.Add(aggregate);

    /// <summary>Assigns ids the way the database would, and makes the queued aggregates part of the store.</summary>
    public int Commit()
    {
        var count = _queued.Count;
        foreach (var aggregate in _queued)
        {
            var type = aggregate.GetType();
            _lastIds[type] = _lastIds.GetValueOrDefault(type) + 1;
            type.GetProperty("Id")!.SetValue(aggregate, _lastIds[type]);

            switch (aggregate)
            {
                case Restaurant r: Restaurants.Add(r); break;
                case Dish d: Dishes.Add(d); break;
                case Customer c: Customers.Add(c); break;
                case Order o: Orders.Add(o); break;
            }
        }

        _queued.Clear();
        return count;
    }
}

/// <summary>Commits like the real one: saves, then publishes the events the aggregates recorded.</summary>
internal sealed class FakeUnitOfWork(FakeStore store, IDomainEventDispatcher dispatcher) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var saved = store.Commit();

        var roots = store.AllAggregates.Where(a => a.DomainEvents.Count > 0).ToList();
        var events = roots.SelectMany(a => a.DomainEvents).ToList();
        roots.ForEach(a => a.ClearDomainEvents());

        await dispatcher.DispatchAsync(events, cancellationToken);
        return saved;
    }
}

internal sealed class FakeRestaurantRepository(FakeStore store) : IRestaurantRepository
{
    public Task<Restaurant?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(store.Restaurants.FirstOrDefault(r => r.Id == id));

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(store.Restaurants.Any(r => r.Id == id));

    public void Add(Restaurant restaurant) => store.Queue(restaurant);
}

internal sealed class FakeDishRepository(FakeStore store) : IDishRepository
{
    public Task<Dish?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(store.Dishes.FirstOrDefault(d => d.Id == id));

    public Task<IReadOnlyList<Dish>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Dish>>(store.Dishes.Where(d => ids.Contains(d.Id)).ToList());

    public void Add(Dish dish) => store.Queue(dish);
}

internal sealed class FakeCustomerRepository(FakeStore store) : ICustomerRepository
{
    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(store.Customers.Any(c => c.Id == id));

    public Task<bool> EmailExistsAsync(Email email, CancellationToken cancellationToken = default)
        => Task.FromResult(store.Customers.Any(c => c.EmailNormalized == email.Normalized));

    public void Add(Customer customer) => store.Queue(customer);
}

internal sealed class FakeOrderRepository(FakeStore store) : IOrderRepository
{
    public Task<Order?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(store.Orders.FirstOrDefault(o => o.Id == id));

    public void Add(Order order) => store.Queue(order);
}

/// <summary>
/// Just enough of the read side for handlers to build their response. Filtering, sorting and paging are the real
/// queries' job and are tested against PostgreSQL in the integration tests, so the list methods here only page.
/// </summary>
internal sealed class FakeQueries(FakeStore store) : IRestaurantQueries, IMenuQueries, ICustomerQueries, IOrderQueries
{
    private static PagedResult<T> Page<T>(IReadOnlyList<T> all, PagedQuery query)
        => new(all.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList(), query.Page, query.PageSize, all.Count);

    Task<RestaurantResponse?> IRestaurantQueries.GetAsync(int id, CancellationToken cancellationToken)
        => Task.FromResult(store.Restaurants.Where(r => r.Id == id).Select(r => new RestaurantResponse(
            r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt, store.Dishes.Count(d => d.RestaurantId == r.Id && d.IsAvailable)))
            .FirstOrDefault());

    Task<PagedResult<RestaurantResponse>> IRestaurantQueries.ListAsync(RestaurantListQuery query, CancellationToken cancellationToken)
        => Task.FromResult(Page<RestaurantResponse>(store.Restaurants.Select(r => new RestaurantResponse(
            r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt, 0)).ToList(), query));

    Task<DishResponse?> IMenuQueries.GetDishAsync(int restaurantId, int dishId, CancellationToken cancellationToken)
        => Task.FromResult(store.Dishes.Where(d => d.Id == dishId && d.RestaurantId == restaurantId).Select(ToResponse).FirstOrDefault());

    Task<PagedResult<DishResponse>> IMenuQueries.ListAsync(int restaurantId, DishListQuery query, CancellationToken cancellationToken)
        => Task.FromResult(Page(store.Dishes.Where(d => d.RestaurantId == restaurantId).Select(ToResponse).ToList(), query));

    Task<CustomerResponse?> ICustomerQueries.GetAsync(int id, CancellationToken cancellationToken)
        => Task.FromResult(store.Customers.Where(c => c.Id == id)
            .Select(c => new CustomerResponse(c.Id, c.FullName, c.Email.Value, c.Phone, c.JoinedAt)).FirstOrDefault());

    Task<OrderResponse?> IOrderQueries.GetAsync(int orderId, CancellationToken cancellationToken)
        => Task.FromResult(store.Orders.Where(o => o.Id == orderId).Select(o => new OrderResponse(
            o.Id, o.Status,
            o.RestaurantId, store.Restaurants.Single(r => r.Id == o.RestaurantId).Name,
            o.CustomerId, store.Customers.Single(c => c.Id == o.CustomerId).FullName,
            o.PlacedAt, o.StatusChangedAt,
            o.Items.Select(i => new OrderItemResponse(i.DishId, i.DishName, i.UnitPrice.Amount, i.Quantity.Value, i.LineTotal.Amount)).ToList(),
            o.Subtotal.Amount, o.DeliveryFee.Amount, o.Total.Amount, o.CancellationReason, o.CancelledAt)).FirstOrDefault());

    Task<PagedResult<OrderSummaryResponse>> IOrderQueries.GetHistoryAsync(int customerId, OrderHistoryQuery query, CancellationToken cancellationToken)
        => Task.FromResult(Page(store.Orders
            .Where(o => o.CustomerId == customerId && (query.Status is null || o.Status == query.Status))
            .OrderByDescending(o => o.PlacedAt).ThenByDescending(o => o.Id)
            .Select(o => new OrderSummaryResponse(o.Id, store.Restaurants.Single(r => r.Id == o.RestaurantId).Name,
                o.Items.Count, o.Total.Amount, o.Status, o.PlacedAt))
            .ToList(), query));

    private static DishResponse ToResponse(Dish d)
        => new(d.Id, d.RestaurantId, d.Name, d.Description, d.Price.Amount, d.Category, d.IsAvailable, d.IsVegetarian);
}
