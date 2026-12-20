using QuickBite.Application.Abstractions;
using QuickBite.Application.Common;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Application.Restaurants;

// One class per use case. A handler loads aggregates through repository ports, asks the aggregate to do the work,
// commits through the unit of work and returns a DTO. It contains no business rules and no EF Core.

/// <summary>US-01: onboard a restaurant.</summary>
public sealed class OnboardRestaurantHandler(
    IRestaurantRepository restaurants,
    IRestaurantQueries queries,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<RestaurantResponse> HandleAsync(CreateRestaurantRequest request, CancellationToken cancellationToken)
    {
        var restaurant = Restaurant.Onboard(request.Name, request.City, clock.GetUtcNow());
        restaurants.Add(restaurant);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await queries.GetAsync(restaurant.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Restaurant), restaurant.Id);
    }
}

/// <summary>One restaurant.</summary>
public sealed class GetRestaurantHandler(IRestaurantQueries queries)
{
    public async Task<RestaurantResponse> HandleAsync(int id, CancellationToken cancellationToken)
        => await queries.GetAsync(id, cancellationToken) ?? throw new NotFoundException(nameof(Restaurant), id);
}

/// <summary>Browse restaurants, filtered, sorted and paged.</summary>
public sealed class ListRestaurantsHandler(IRestaurantQueries queries)
{
    public Task<PagedResult<RestaurantResponse>> HandleAsync(RestaurantListQuery query, CancellationToken cancellationToken)
        => queries.ListAsync(query, cancellationToken);
}

/// <summary>Open or close a restaurant.</summary>
public sealed class SetRestaurantOpenStatusHandler(
    IRestaurantRepository restaurants,
    IRestaurantQueries queries,
    IUnitOfWork unitOfWork)
{
    public async Task<RestaurantResponse> HandleAsync(int id, bool isOpen, CancellationToken cancellationToken)
    {
        var restaurant = await restaurants.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Restaurant), id);

        if (restaurant.IsOpen != isOpen)
        {
            restaurant.SetOpen(isOpen);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await queries.GetAsync(id, cancellationToken) ?? throw new NotFoundException(nameof(Restaurant), id);
    }
}
