using QuickBite.Application.Abstractions;
using QuickBite.Application.Common;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Restaurants;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Application.Menu;

/// <summary>US-05: add a dish to a restaurant's menu.</summary>
public sealed class AddDishHandler(
    IRestaurantRepository restaurants,
    IDishRepository dishes,
    IMenuQueries queries,
    IUnitOfWork unitOfWork)
{
    public async Task<DishResponse> HandleAsync(int restaurantId, DishRequest request, CancellationToken cancellationToken)
    {
        if (!await restaurants.ExistsAsync(restaurantId, cancellationToken))
            throw new NotFoundException(nameof(Restaurant), restaurantId);

        var dish = Dish.Create(restaurantId, request.Name, request.Description, Money.Inr(request.Price!.Value),
            request.Category!.Value, request.IsVegetarian ?? false);
        dishes.Add(dish);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await queries.GetDishAsync(restaurantId, dish.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Dish), dish.Id);
    }
}

/// <summary>US-06: edit a dish. Orders keep their own copy of name and price, so nothing else needs to change.</summary>
public sealed class EditDishHandler(
    IRestaurantRepository restaurants,
    IDishRepository dishes,
    IMenuQueries queries,
    IUnitOfWork unitOfWork)
{
    public async Task<DishResponse> HandleAsync(int restaurantId, int dishId, DishRequest request, CancellationToken cancellationToken)
    {
        var dish = await DishLookup.FindAsync(restaurants, dishes, restaurantId, dishId, cancellationToken);
        dish.Update(request.Name, request.Description, Money.Inr(request.Price!.Value), request.Category!.Value, request.IsVegetarian);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await queries.GetDishAsync(restaurantId, dishId, cancellationToken)
            ?? throw new NotFoundException(nameof(Dish), dishId);
    }
}

/// <summary>Mark a dish available or unavailable for ordering.</summary>
public sealed class SetDishAvailabilityHandler(
    IRestaurantRepository restaurants,
    IDishRepository dishes,
    IMenuQueries queries,
    IUnitOfWork unitOfWork)
{
    public async Task<DishResponse> HandleAsync(int restaurantId, int dishId, bool isAvailable, CancellationToken cancellationToken)
    {
        var dish = await DishLookup.FindAsync(restaurants, dishes, restaurantId, dishId, cancellationToken);
        if (dish.IsAvailable != isAvailable)
        {
            dish.SetAvailability(isAvailable);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await queries.GetDishAsync(restaurantId, dishId, cancellationToken)
            ?? throw new NotFoundException(nameof(Dish), dishId);
    }
}

/// <summary>One dish of a restaurant.</summary>
public sealed class GetDishHandler(IRestaurantRepository restaurants, IMenuQueries queries)
{
    public async Task<DishResponse> HandleAsync(int restaurantId, int dishId, CancellationToken cancellationToken)
    {
        if (!await restaurants.ExistsAsync(restaurantId, cancellationToken))
            throw new NotFoundException(nameof(Restaurant), restaurantId);

        return await queries.GetDishAsync(restaurantId, dishId, cancellationToken)
            ?? throw new NotFoundException(nameof(Dish), dishId);
    }
}

/// <summary>A restaurant's menu, filtered, sorted and paged.</summary>
public sealed class ListMenuHandler(IRestaurantRepository restaurants, IMenuQueries queries)
{
    public async Task<PagedResult<DishResponse>> HandleAsync(int restaurantId, DishListQuery query, CancellationToken cancellationToken)
    {
        if (!await restaurants.ExistsAsync(restaurantId, cancellationToken))
            throw new NotFoundException(nameof(Restaurant), restaurantId);

        return await queries.ListAsync(restaurantId, query, cancellationToken);
    }
}

internal static class DishLookup
{
    /// <summary>A dish id from a different restaurant is treated as "not found" under this restaurant.</summary>
    public static async Task<Dish> FindAsync(
        IRestaurantRepository restaurants, IDishRepository dishes, int restaurantId, int dishId, CancellationToken cancellationToken)
    {
        if (!await restaurants.ExistsAsync(restaurantId, cancellationToken))
            throw new NotFoundException(nameof(Restaurant), restaurantId);

        var dish = await dishes.GetByIdAsync(dishId, cancellationToken);
        return dish is not null && dish.RestaurantId == restaurantId
            ? dish
            : throw new NotFoundException(nameof(Dish), dishId);
    }
}
