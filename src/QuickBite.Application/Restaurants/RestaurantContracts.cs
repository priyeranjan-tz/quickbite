using System.ComponentModel.DataAnnotations;
using QuickBite.Application.Common;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Application.Restaurants;

public sealed class CreateRestaurantRequest
{
    [Required, StringLength(Restaurant.NameMaxLength)]
    public string Name { get; init; } = "";

    [Required, StringLength(Restaurant.CityMaxLength)]
    public string City { get; init; } = "";
}

public sealed class SetOpenStatusRequest
{
    [Required]
    public bool? IsOpen { get; init; }
}

public enum RestaurantSortField
{
    Name = 1,
    JoinedAt = 2
}

public sealed class RestaurantListQuery : PagedQuery
{
    [StringLength(Restaurant.CityMaxLength)]
    public string? City { get; init; }

    public bool? IsOpen { get; init; }

    [EnumDataType(typeof(RestaurantSortField))]
    public RestaurantSortField SortBy { get; init; } = RestaurantSortField.Name;

    [EnumDataType(typeof(SortDirection))]
    public SortDirection SortDirection { get; init; } = SortDirection.Asc;
}

public sealed record RestaurantResponse(
    int Id,
    string Name,
    string City,
    bool IsOpen,
    DateTimeOffset JoinedAt,
    int AvailableDishCount);

/// <summary>Read side of the restaurant use cases: returns ready-made DTOs, never entities. Implemented in Infrastructure.</summary>
public interface IRestaurantQueries
{
    Task<RestaurantResponse?> GetAsync(int id, CancellationToken cancellationToken);
    Task<PagedResult<RestaurantResponse>> ListAsync(RestaurantListQuery query, CancellationToken cancellationToken);
}
