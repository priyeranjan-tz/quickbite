using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuickBite.Domain.Entities;
using QuickBite.Domain.Enums;

namespace QuickBite.Infrastructure.Persistence;

/// <summary>
/// Sample data for trying the API from a fresh clone. It only runs against an empty database, so
/// restarting the API never duplicates or overwrites anything.
/// </summary>
public static class SampleDataSeeder
{
    public static async Task SeedAsync(QuickBiteDbContext db, ILogger logger, CancellationToken ct = default)
    {
        if (await db.Restaurants.AnyAsync(ct))
        {
            logger.LogInformation("Sample data skipped: the database already contains restaurants");
            return;
        }

        var now = DateTimeOffset.UtcNow;

        var spiceRoute = Restaurant.Onboard("Spice Route", "Bengaluru", now.AddDays(-90));
        var dosaCorner = Restaurant.Onboard("Dosa Corner", "Bengaluru", now.AddDays(-60));
        var bombayBites = Restaurant.Onboard("Bombay Bites", "Mumbai", now.AddDays(-45));
        var delhiDarbar = Restaurant.Onboard("Delhi Darbar", "Delhi", now.AddDays(-30));
        var midnightPizzeria = Restaurant.Onboard("Midnight Pizzeria", "Mumbai", now.AddDays(-10)); // stays closed

        spiceRoute.SetOpen(true);
        dosaCorner.SetOpen(true);
        bombayBites.SetOpen(true);
        delhiDarbar.SetOpen(true);

        AddDishes(spiceRoute,
            ("Paneer Tikka", "Char-grilled cottage cheese with mint chutney", 280.00m, DishCategory.Starter, true),
            ("Chicken 65", "Crisp fried chicken tossed with curry leaves", 260.00m, DishCategory.Starter, true),
            ("Butter Chicken", "Tandoori chicken in a creamy tomato gravy", 420.00m, DishCategory.MainCourse, true),
            ("Dal Makhani", "Slow-cooked black lentils", 320.00m, DishCategory.MainCourse, true),
            ("Gulab Jamun", null, 120.00m, DishCategory.Dessert, true),
            ("Masala Chai", null, 80.00m, DishCategory.Beverage, true),
            ("Mango Lassi", "Sold out for the day", 110.00m, DishCategory.Beverage, false));

        AddDishes(dosaCorner,
            ("Masala Dosa", "Crisp rice crepe with spiced potato", 150.00m, DishCategory.MainCourse, true),
            ("Idli Sambar", "Three steamed idlis with sambar", 99.99m, DishCategory.Starter, true),
            ("Medu Vada", null, 90.00m, DishCategory.Starter, true),
            ("Filter Coffee", "South Indian filter coffee", 60.00m, DishCategory.Beverage, true),
            ("Rava Kesari", null, 70.00m, DishCategory.Dessert, true));

        AddDishes(bombayBites,
            ("Vada Pav", "Mumbai's favourite street burger", 40.00m, DishCategory.Starter, true),
            ("Pav Bhaji", "Buttery mashed vegetable curry with pav", 180.00m, DishCategory.MainCourse, true),
            ("Bombay Sandwich", null, 120.00m, DishCategory.Starter, true),
            ("Cutting Chai", null, 30.00m, DishCategory.Beverage, true),
            ("Kulfi Falooda", "Rose kulfi with vermicelli", 160.00m, DishCategory.Dessert, true));

        AddDishes(delhiDarbar,
            ("Seekh Kebab", "Minced lamb skewers", 350.00m, DishCategory.Starter, true),
            ("Mutton Rogan Josh", "Kashmiri-style slow-cooked mutton", 650.00m, DishCategory.MainCourse, true),
            ("Chole Bhature", null, 220.00m, DishCategory.MainCourse, true),
            ("Phirni", null, 140.00m, DishCategory.Dessert, true),
            ("Sweet Lassi", null, 90.00m, DishCategory.Beverage, true));

        AddDishes(midnightPizzeria,
            ("Margherita Pizza", "Tomato, mozzarella and basil", 399.00m, DishCategory.MainCourse, true),
            ("Garlic Bread", null, 149.00m, DishCategory.Starter, true),
            ("Tiramisu", null, 249.00m, DishCategory.Dessert, true));

        db.Restaurants.AddRange(spiceRoute, dosaCorner, bombayBites, delhiDarbar, midnightPizzeria);

        db.Customers.AddRange(
            Customer.SignUp("Asha Verma", "asha.verma@example.com", "9876543210", now.AddDays(-80)),
            Customer.SignUp("Rohan Mehta", "rohan.mehta@example.com", "9123456780", now.AddDays(-40)),
            Customer.SignUp("Priya Nair", "priya.nair@example.com", "9988776655", now.AddDays(-5)));

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Sample data inserted: {Restaurants} restaurants, {Customers} customers", 5, 3);
    }

    private static void AddDishes(Restaurant restaurant,
        params (string Name, string? Description, decimal Price, DishCategory Category, bool Available)[] dishes)
    {
        foreach (var (name, description, price, category, available) in dishes)
        {
            var dish = Dish.Create(0, name, description, price, category);
            dish.SetAvailability(available);
            restaurant.Dishes.Add(dish);
        }
    }
}
