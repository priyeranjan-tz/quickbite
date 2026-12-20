using QuickBite.Domain.Enums;

namespace QuickBite.Domain.Entities;

public class Dish
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;
    public const decimal MaxPrice = 10_000m;

    public int Id { get; private set; }
    public int RestaurantId { get; private set; }
    public Restaurant Restaurant { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public decimal Price { get; private set; }
    public DishCategory Category { get; private set; }
    public bool IsAvailable { get; private set; }

    private Dish() { }

    /// <summary>US-05 AC3: a new dish is available for ordering by default.</summary>
    public static Dish Create(int restaurantId, string name, string? description, decimal price, DishCategory category) => new()
    {
        RestaurantId = restaurantId,
        Name = name.Trim(),
        Description = Normalize(description),
        Price = price,
        Category = category,
        IsAvailable = true
    };

    public void Update(string name, string? description, decimal price, DishCategory category)
    {
        Name = name.Trim();
        Description = Normalize(description);
        Price = price;
        Category = category;
    }

    public void SetAvailability(bool isAvailable) => IsAvailable = isAvailable;

    private static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
