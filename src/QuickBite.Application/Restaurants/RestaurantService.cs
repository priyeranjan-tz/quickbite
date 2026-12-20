using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuickBite.Application.Abstractions;
using QuickBite.Application.Common;
using QuickBite.Domain.Entities;
using QuickBite.Domain.Exceptions;

namespace QuickBite.Application.Restaurants;

public interface IRestaurantService
{
    Task<RestaurantResponse> CreateAsync(CreateRestaurantRequest request, CancellationToken ct);
    Task<RestaurantResponse> GetAsync(int id, CancellationToken ct);
    Task<PagedResult<RestaurantResponse>> ListAsync(RestaurantListQuery query, CancellationToken ct);
    Task<RestaurantResponse> SetOpenStatusAsync(int id, bool isOpen, CancellationToken ct);
}

public sealed class RestaurantService(
    IQuickBiteDbContext db,
    TimeProvider clock,
    ILogger<RestaurantService> logger) : IRestaurantService
{
    public async Task<RestaurantResponse> CreateAsync(CreateRestaurantRequest request, CancellationToken ct)
    {
        var restaurant = Restaurant.Onboard(request.Name, request.City, clock.GetUtcNow());
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Restaurant {RestaurantId} onboarded in {City}", restaurant.Id, restaurant.City);
        return await GetAsync(restaurant.Id, ct);
    }

    public async Task<RestaurantResponse> GetAsync(int id, CancellationToken ct)
    {
        var restaurant = await db.Restaurants
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(RestaurantResponse.Projection)
            .SingleOrDefaultAsync(ct);

        return restaurant ?? throw new NotFoundException(nameof(Restaurant), id);
    }

    public Task<PagedResult<RestaurantResponse>> ListAsync(RestaurantListQuery query, CancellationToken ct)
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
        return ordered
            .ThenByDirection(r => r.Id, query.SortDirection)
            .Select(RestaurantResponse.Projection)
            .ToPagedResultAsync(query, ct);
    }

    public async Task<RestaurantResponse> SetOpenStatusAsync(int id, bool isOpen, CancellationToken ct)
    {
        var restaurant = await db.Restaurants.SingleOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException(nameof(Restaurant), id);

        if (restaurant.IsOpen != isOpen)
        {
            restaurant.SetOpen(isOpen);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Restaurant {RestaurantId} is now {State}", id, isOpen ? "open" : "closed");
        }

        return await GetAsync(id, ct);
    }
}
