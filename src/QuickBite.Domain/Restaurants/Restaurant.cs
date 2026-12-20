using QuickBite.Domain.Common;

namespace QuickBite.Domain.Restaurants;

/// <summary>
/// Aggregate root. Its menu is a separate aggregate (<c>Dish</c>) that points back here by id: a restaurant
/// does not need to load its whole menu to be opened or closed.
/// </summary>
public class Restaurant : AggregateRoot<int>
{
    public const int NameMaxLength = 100;
    public const int CityMaxLength = 100;

    public string Name { get; private set; } = null!;
    public string City { get; private set; } = null!;
    public bool IsOpen { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }

    private Restaurant() { }

    /// <summary>US-01 AC2: a new restaurant starts closed and records when it joined.</summary>
    public static Restaurant Onboard(string name, string city, DateTimeOffset joinedAt) => new()
    {
        Name = name.Trim(),
        City = city.Trim(),
        IsOpen = false,
        JoinedAt = joinedAt
    };

    public void SetOpen(bool isOpen) => IsOpen = isOpen;
}
