using System.Reflection;
using Microsoft.EntityFrameworkCore;
using QuickBite.Domain.Entities;
using QuickBite.Domain.Enums;
using QuickBite.Infrastructure.Persistence;

namespace QuickBite.UnitTests;

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    /// <summary>A fresh, isolated in-memory database per test.</summary>
    public static QuickBiteDbContext NewDb()
        => new(new DbContextOptionsBuilder<QuickBiteDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    /// <summary>Entities have private id setters (EF assigns them); plain unit tests assign them by reflection.</summary>
    public static T WithId<T>(this T entity, int id) where T : class
    {
        typeof(T).GetProperty("Id", BindingFlags.Public | BindingFlags.Instance)!.SetValue(entity, id);
        return entity;
    }

    public static Restaurant OpenRestaurant(int id = 1, string name = "Spice Route")
    {
        var restaurant = Restaurant.Onboard(name, "Bengaluru", Now).WithId(id);
        restaurant.SetOpen(true);
        return restaurant;
    }

    public static Restaurant ClosedRestaurant(int id = 1) => Restaurant.Onboard("Closed Cafe", "Pune", Now).WithId(id);

    public static QuickBite.Domain.Entities.Dish Dish(int id, int restaurantId, string name = "Paneer Tikka", decimal price = 100m,
        bool available = true, DishCategory category = DishCategory.Starter)
    {
        var dish = QuickBite.Domain.Entities.Dish.Create(restaurantId, name, null, price, category).WithId(id);
        dish.SetAvailability(available);
        return dish;
    }

    public static DeliveryFeePolicy DefaultFee { get; } = new(40m, 500m);
}
