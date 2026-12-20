using System.ComponentModel.DataAnnotations;
using QuickBite.Application.Common;
using QuickBite.Domain.Menu;

namespace QuickBite.Application.Menu;

/// <summary>Body for both adding (US-05) and editing (US-06) a dish: the same rules apply to both.</summary>
public sealed class DishRequest
{
    [Required, StringLength(Dish.NameMaxLength)]
    public string Name { get; init; } = "";

    [StringLength(Dish.DescriptionMaxLength)]
    public string? Description { get; init; }

    // Nullable so that a missing price is a validation error rather than a silent 0.
    [Required, Range(0.01, 10_000.00), MaxDecimalPlaces(2)]
    public decimal? Price { get; init; }

    [Required, EnumDataType(typeof(DishCategory))]
    public DishCategory? Category { get; init; }

    /// <summary>US-15 AC1. Optional: omitted means "not vegetarian" when adding and "leave as is" when editing.</summary>
    public bool? IsVegetarian { get; init; }
}

public sealed class SetAvailabilityRequest
{
    [Required]
    public bool? IsAvailable { get; init; }
}

public enum DishSortField
{
    Name = 1,
    Price = 2
}

public sealed class DishListQuery : PagedQuery
{
    [EnumDataType(typeof(DishCategory))]
    public DishCategory? Category { get; init; }

    [Range(0.0, 1_000_000.0)]
    public decimal? MaxPrice { get; init; }

    public bool AvailableOnly { get; init; }

    /// <summary>US-15 AC3: show only vegetarian dishes.</summary>
    public bool VegetarianOnly { get; init; }

    [EnumDataType(typeof(DishSortField))]
    public DishSortField SortBy { get; init; } = DishSortField.Name;

    [EnumDataType(typeof(SortDirection))]
    public SortDirection SortDirection { get; init; } = SortDirection.Asc;
}

public sealed record DishResponse(
    int Id,
    int RestaurantId,
    string Name,
    string? Description,
    decimal Price,
    DishCategory Category,
    bool IsAvailable,
    bool IsVegetarian);

/// <summary>Read side of the menu use cases. Implemented in Infrastructure.</summary>
public interface IMenuQueries
{
    /// <summary>The dish, or null when it does not exist under that restaurant.</summary>
    Task<DishResponse?> GetDishAsync(int restaurantId, int dishId, CancellationToken cancellationToken);

    Task<PagedResult<DishResponse>> ListAsync(int restaurantId, DishListQuery query, CancellationToken cancellationToken);
}
