using QuickBite.Domain.Common;
using QuickBite.Domain.Exceptions;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Domain.Menu;

/// <summary>
/// Aggregate root of the menu. It belongs to one restaurant and refers to it by id only, so changing a price
/// never has to load (or lock) the restaurant or any order.
/// </summary>
public class Dish : AggregateRoot<int>
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;
    public const decimal MaxPrice = 10_000m;

    public int RestaurantId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public Money Price { get; private set; } = null!;
    public DishCategory Category { get; private set; }
    public bool IsAvailable { get; private set; }

    /// <summary>US-15: dishes that existed before the vegetarian flag was introduced are not vegetarian.</summary>
    public bool IsVegetarian { get; private set; }

    private Dish() { }

    /// <summary>US-05 AC3: a new dish is available for ordering by default.</summary>
    public static Dish Create(int restaurantId, string name, string? description, Money price, DishCategory category,
        bool isVegetarian = false)
    {
        EnsureSellablePrice(price);

        return new Dish
        {
            RestaurantId = restaurantId,
            Name = name.Trim(),
            Description = Normalize(description),
            Price = price,
            Category = category,
            IsAvailable = true,
            IsVegetarian = isVegetarian
        };
    }

    /// <param name="isVegetarian">When null the current flag is kept, so clients that predate US-15 and never send it cannot accidentally un-mark a dish.</param>
    public void Update(string name, string? description, Money price, DishCategory category, bool? isVegetarian = null)
    {
        EnsureSellablePrice(price);

        Name = name.Trim();
        Description = Normalize(description);
        Price = price;
        Category = category;
        IsVegetarian = isVegetarian ?? IsVegetarian;
    }

    public void SetAvailability(bool isAvailable) => IsAvailable = isAvailable;

    private static void EnsureSellablePrice(Money price)
    {
        if (price.Amount <= 0 || price.Amount > MaxPrice)
            throw new InvalidValueException($"A dish price must be above 0 and at most {MaxPrice:0.##}.");
    }

    private static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
