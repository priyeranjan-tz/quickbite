using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using QuickBite.Application.Common;
using QuickBite.Domain.Entities;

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
    int AvailableDishCount)
{
    /// <summary>Translated to SQL, so the dish count is a subquery rather than loading every dish.</summary>
    public static readonly Expression<Func<Restaurant, RestaurantResponse>> Projection = r => new RestaurantResponse(
        r.Id, r.Name, r.City, r.IsOpen, r.JoinedAt, r.Dishes.Count(d => d.IsAvailable));
}
