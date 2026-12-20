using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuickBite.Application.Abstractions;
using QuickBite.Application.Common;
using QuickBite.Domain.Entities;
using QuickBite.Domain.Exceptions;

namespace QuickBite.Application.Menu;

public interface IMenuService
{
    Task<DishResponse> AddDishAsync(int restaurantId, DishRequest request, CancellationToken ct);
    Task<DishResponse> UpdateDishAsync(int restaurantId, int dishId, DishRequest request, CancellationToken ct);
    Task<DishResponse> SetAvailabilityAsync(int restaurantId, int dishId, bool isAvailable, CancellationToken ct);
    Task<PagedResult<DishResponse>> ListAsync(int restaurantId, DishListQuery query, CancellationToken ct);
    Task<DishResponse> GetDishAsync(int restaurantId, int dishId, CancellationToken ct);
}

public sealed class MenuService(IQuickBiteDbContext db, ILogger<MenuService> logger) : IMenuService
{
    public async Task<DishResponse> AddDishAsync(int restaurantId, DishRequest request, CancellationToken ct)
    {
        await EnsureRestaurantExistsAsync(restaurantId, ct);

        var dish = Dish.Create(restaurantId, request.Name, request.Description, request.Price!.Value, request.Category!.Value,
            request.IsVegetarian ?? false);
        db.Dishes.Add(dish);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Dish {DishId} added to restaurant {RestaurantId}", dish.Id, restaurantId);
        return await GetDishAsync(restaurantId, dish.Id, ct);
    }

    public async Task<DishResponse> UpdateDishAsync(int restaurantId, int dishId, DishRequest request, CancellationToken ct)
    {
        var dish = await FindTrackedDishAsync(restaurantId, dishId, ct);
        dish.Update(request.Name, request.Description, request.Price!.Value, request.Category!.Value, request.IsVegetarian);
        await db.SaveChangesAsync(ct);

        // Orders keep their own copy of name and price (US-06 AC2), so nothing else needs to change.
        logger.LogInformation("Dish {DishId} of restaurant {RestaurantId} updated", dishId, restaurantId);
        return await GetDishAsync(restaurantId, dishId, ct);
    }

    public async Task<DishResponse> SetAvailabilityAsync(int restaurantId, int dishId, bool isAvailable, CancellationToken ct)
    {
        var dish = await FindTrackedDishAsync(restaurantId, dishId, ct);
        if (dish.IsAvailable != isAvailable)
        {
            dish.SetAvailability(isAvailable);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Dish {DishId} of restaurant {RestaurantId} is now {State}",
                dishId, restaurantId, isAvailable ? "available" : "unavailable");
        }

        return await GetDishAsync(restaurantId, dishId, ct);
    }

    public async Task<DishResponse> GetDishAsync(int restaurantId, int dishId, CancellationToken ct)
    {
        await EnsureRestaurantExistsAsync(restaurantId, ct);

        var dish = await db.Dishes.AsNoTracking()
            .Where(d => d.Id == dishId && d.RestaurantId == restaurantId)
            .Select(DishResponse.Projection)
            .SingleOrDefaultAsync(ct);

        return dish ?? throw new NotFoundException(nameof(Dish), dishId);
    }

    public async Task<PagedResult<DishResponse>> ListAsync(int restaurantId, DishListQuery query, CancellationToken ct)
    {
        await EnsureRestaurantExistsAsync(restaurantId, ct);

        var dishes = db.Dishes.AsNoTracking().Where(d => d.RestaurantId == restaurantId);

        if (query.Category is { } category)
            dishes = dishes.Where(d => d.Category == category);

        if (query.MaxPrice is { } maxPrice)
            dishes = dishes.Where(d => d.Price <= maxPrice);

        if (query.AvailableOnly)
            dishes = dishes.Where(d => d.IsAvailable);

        if (query.VegetarianOnly)
            dishes = dishes.Where(d => d.IsVegetarian);

        var ordered = query.SortBy switch
        {
            DishSortField.Price => dishes.OrderByDirection(d => d.Price, query.SortDirection),
            _ => dishes.OrderByDirection(d => d.Name, query.SortDirection)
        };

        return await ordered
            .ThenByDirection(d => d.Id, query.SortDirection)
            .Select(DishResponse.Projection)
            .ToPagedResultAsync(query, ct);
    }

    private async Task EnsureRestaurantExistsAsync(int restaurantId, CancellationToken ct)
    {
        if (!await db.Restaurants.AnyAsync(r => r.Id == restaurantId, ct))
            throw new NotFoundException(nameof(Restaurant), restaurantId);
    }

    private async Task<Dish> FindTrackedDishAsync(int restaurantId, int dishId, CancellationToken ct)
    {
        await EnsureRestaurantExistsAsync(restaurantId, ct);

        // A dish id from a different restaurant is treated as "not found" under this restaurant.
        return await db.Dishes.SingleOrDefaultAsync(d => d.Id == dishId && d.RestaurantId == restaurantId, ct)
            ?? throw new NotFoundException(nameof(Dish), dishId);
    }
}
