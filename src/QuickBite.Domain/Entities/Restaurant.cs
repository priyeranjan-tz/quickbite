namespace QuickBite.Domain.Entities;

public class Restaurant
{
    public const int NameMaxLength = 100;
    public const int CityMaxLength = 100;

    public int Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string City { get; private set; } = null!;
    public bool IsOpen { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }

    public ICollection<Dish> Dishes { get; private set; } = new List<Dish>();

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
