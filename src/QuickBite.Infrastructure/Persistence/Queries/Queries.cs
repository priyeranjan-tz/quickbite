using Microsoft.EntityFrameworkCore;
using QuickBite.Application.Common;
using QuickBite.Application.Customers;
using QuickBite.Application.Menu;
using QuickBite.Application.Orders;
using QuickBite.Application.Restaurants;

namespace QuickBite.Infrastructure.Persistence.Queries;

// Read side. These go straight to SQL and project into the response DTOs, so listing and detail screens never
// load aggregates (and never pay for tracking). Aggregates are for changing state; DTOs are for showing it.

internal sealed class RestaurantQueries(QuickBiteDbContext db) : IRestaurantQueries
{
    public Task<RestaurantResponse?> GetAsync(int id, CancellationToken cancellationToken)
        => Project(db.Restaurants.AsNoTracking().Where(r => r.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<PagedResult<RestaurantResponse>> ListAsync(RestaurantListQuery query, CancellationToken cancellationToken)
    {
        var restaurants = db.Restaurants.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.City))
        {
            var city = query.City.Trim().ToLower();
            restaurants = restaurants.Where(r => r.City.ToLower() == city);
        }

        if (query.IsOpen is { } isOpen)
            restaurants = restaurants.Where(r => r.IsOpen == isOpen);

        var ordered = query.SortBy switch
        {
            RestaurantSortField.JoinedAt => restaurants.OrderByDirection(r => r.JoinedAt, query.SortDirection),
            _ => restaurants.OrderByDirection(r => r.Name, query.SortDirection)
        };

        // Id as the final tie-breaker keeps page boundaries stable.
        return Project(ordered.ThenByDirection(r => r.Id, query.SortDirection)).ToPagedResultAsync(query, cancellationToken);
    }

    /// <summary>The dish count is a correlated subquery, so no dishes are loaded.</summary>
    private IQueryable<RestaurantResponse> Project(IQueryable<Domain.Restaurants.Restaurant> source)
        => source.Select(r => new RestaurantResponse(
            r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt,
            db.Dishes.Count(d => d.RestaurantId == r.Id && d.IsAvailable)));
}

internal sealed class MenuQueries(QuickBiteDbContext db) : IMenuQueries
{
    public Task<DishResponse?> GetDishAsync(int restaurantId, int dishId, CancellationToken cancellationToken)
        => Project(db.Dishes.AsNoTracking().Where(d => d.Id == dishId && d.RestaurantId == restaurantId))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PagedResult<DishResponse>> ListAsync(int restaurantId, DishListQuery query, CancellationToken cancellationToken)
    {
        var dishes = db.Dishes.AsNoTracking().Where(d => d.RestaurantId == restaurantId);

        if (query.Category is { } category)
            dishes = dishes.Where(d => d.Category == category);

        if (query.MaxPrice is { } maxPrice)
            dishes = dishes.Where(d => d.Price.Amount <= maxPrice);

        if (query.AvailableOnly)
            dishes = dishes.Where(d => d.IsAvailable);

        if (query.VegetarianOnly)
            dishes = dishes.Where(d => d.IsVegetarian);

        var ordered = query.SortBy switch
        {
            DishSortField.Price => dishes.OrderByDirection(d => d.Price.Amount, query.SortDirection),
            _ => dishes.OrderByDirection(d => d.Name, query.SortDirection)
        };

        return Project(ordered.ThenByDirection(d => d.Id, query.SortDirection)).ToPagedResultAsync(query, cancellationToken);
    }

    private static IQueryable<DishResponse> Project(IQueryable<Domain.Menu.Dish> source)
        => source.Select(d => new DishResponse(
            d.Id, d.RestaurantId, d.Name, d.Description, d.Price.Amount, d.Category, d.IsAvailable, d.IsVegetarian));
}

internal sealed class CustomerQueries(QuickBiteDbContext db) : ICustomerQueries
{
    public Task<CustomerResponse?> GetAsync(int id, CancellationToken cancellationToken)
        => db.Customers.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CustomerResponse(c.Id, c.FullName, c.Email.Value, c.Phone, c.JoinedAt))
            .SingleOrDefaultAsync(cancellationToken);
}

internal sealed class OrderQueries(QuickBiteDbContext db) : IOrderQueries
{
    /// <summary>
    /// Translated into one SQL statement (orders joined to restaurant, customer and lines),
    /// so loading an order never costs a query per dish.
    /// </summary>
    public Task<OrderResponse?> GetAsync(int orderId, CancellationToken cancellationToken)
        => (from o in db.Orders.AsNoTracking()
            where o.Id == orderId
            join r in db.Restaurants on o.RestaurantId equals r.Id
            join c in db.Customers on o.CustomerId equals c.Id
            select new OrderResponse(
                o.Id,
                o.Status,
                o.RestaurantId,
                r.Name,
                o.CustomerId,
                c.FullName,
                o.PlacedAt,
                o.StatusChangedAt,
                o.Items.OrderBy(i => i.Id)
                    .Select(i => new OrderItemResponse(i.DishId, i.DishName, i.UnitPrice.Amount, i.Quantity.Value, i.LineTotal.Amount))
                    .ToList(),
                o.Subtotal.Amount,
                o.DeliveryFee.Amount,
                o.Total.Amount,
                o.CancellationReason,
                o.CancelledAt))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PagedResult<OrderSummaryResponse>> GetHistoryAsync(
        int customerId, OrderHistoryQuery query, CancellationToken cancellationToken)
    {
        var orders = db.Orders.AsNoTracking().Where(o => o.CustomerId == customerId);

        if (query.Status is { } status)
            orders = orders.Where(o => o.Status == status);

        // Newest first; Id breaks ties between orders placed at the same instant.
        return (from o in orders
                join r in db.Restaurants on o.RestaurantId equals r.Id
                orderby o.PlacedAt descending, o.Id descending
                select new OrderSummaryResponse(o.Id, r.Name, o.Items.Count, o.Total.Amount, o.Status, o.PlacedAt))
            .ToPagedResultAsync(query, cancellationToken);
    }
}
