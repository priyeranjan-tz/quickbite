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

    /// <summary>US-15: dishes that existed before the vegetarian flag was introduced are not vegetarian.</summary>
    public bool IsVegetarian { get; private set; }

    private Dish() { }

    /// <summary>US-05 AC3: a new dish is available for ordering by default.</summary>
    public static Dish Create(int restaurantId, string name, string? description, decimal price, DishCategory category,
        bool isVegetarian = false) => new()
    {
        RestaurantId = restaurantId,
        Name = name.Trim(),
        Description = Normalize(description),
        Price = price,
        Category = category,
        IsAvailable = true,
        IsVegetarian = isVegetarian
    };

    /// <param name="isVegetarian">When null the current flag is kept, so clients that predate US-15 and never send it cannot accidentally un-mark a dish.</param>
    public void Update(string name, string? description, decimal price, DishCategory category, bool? isVegetarian = null)
    {
        Name = name.Trim();
        Description = Normalize(description);
        Price = price;
        Category = category;
        IsVegetarian = isVegetarian ?? IsVegetarian;
    }

    public void SetAvailability(bool isAvailable) => IsAvailable = isAvailable;

    private static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
