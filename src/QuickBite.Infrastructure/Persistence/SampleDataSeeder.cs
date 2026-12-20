using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Restaurants;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Infrastructure.Persistence;

/// <summary>
/// Sample data for trying the API from a fresh clone. It only runs against an empty database, so
/// restarting the API never duplicates or overwrites anything.
/// </summary>
public static class SampleDataSeeder
{
    private const bool Veg = true;
    private const bool NonVeg = false;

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

        // Restaurants first: the database assigns their ids, and dishes refer to a restaurant by that id.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Restaurants.AddRange(spiceRoute, dosaCorner, bombayBites, delhiDarbar, midnightPizzeria);
        await db.SaveChangesAsync(ct);

        AddDishes(db, spiceRoute,
            ("Paneer Tikka", "Char-grilled cottage cheese with mint chutney", 280.00m, DishCategory.Starter, true, Veg),
            ("Chicken 65", "Crisp fried chicken tossed with curry leaves", 260.00m, DishCategory.Starter, true, NonVeg),
            ("Butter Chicken", "Tandoori chicken in a creamy tomato gravy", 420.00m, DishCategory.MainCourse, true, NonVeg),
            ("Dal Makhani", "Slow-cooked black lentils", 320.00m, DishCategory.MainCourse, true, Veg),
            ("Gulab Jamun", null, 120.00m, DishCategory.Dessert, true, Veg),
            ("Masala Chai", null, 80.00m, DishCategory.Beverage, true, Veg),
            ("Mango Lassi", "Sold out for the day", 110.00m, DishCategory.Beverage, false, Veg));

        AddDishes(db, dosaCorner,
            ("Masala Dosa", "Crisp rice crepe with spiced potato", 150.00m, DishCategory.MainCourse, true, Veg),
            ("Idli Sambar", "Three steamed idlis with sambar", 99.99m, DishCategory.Starter, true, Veg),
            ("Medu Vada", null, 90.00m, DishCategory.Starter, true, Veg),
            ("Filter Coffee", "South Indian filter coffee", 60.00m, DishCategory.Beverage, true, Veg),
            ("Rava Kesari", null, 70.00m, DishCategory.Dessert, true, Veg));

        AddDishes(db, bombayBites,
            ("Vada Pav", "Mumbai's favourite street burger", 40.00m, DishCategory.Starter, true, Veg),
            ("Pav Bhaji", "Buttery mashed vegetable curry with pav", 180.00m, DishCategory.MainCourse, true, Veg),
            ("Bombay Sandwich", null, 120.00m, DishCategory.Starter, true, Veg),
            ("Cutting Chai", null, 30.00m, DishCategory.Beverage, true, Veg),
            ("Kulfi Falooda", "Rose kulfi with vermicelli", 160.00m, DishCategory.Dessert, true, Veg));

        AddDishes(db, delhiDarbar,
            ("Seekh Kebab", "Minced lamb skewers", 350.00m, DishCategory.Starter, true, NonVeg),
            ("Mutton Rogan Josh", "Kashmiri-style slow-cooked mutton", 650.00m, DishCategory.MainCourse, true, NonVeg),
            ("Chole Bhature", null, 220.00m, DishCategory.MainCourse, true, Veg),
            ("Phirni", null, 140.00m, DishCategory.Dessert, true, Veg),
            ("Sweet Lassi", null, 90.00m, DishCategory.Beverage, true, Veg));

        AddDishes(db, midnightPizzeria,
            ("Margherita Pizza", "Tomato, mozzarella and basil", 399.00m, DishCategory.MainCourse, true, Veg),
            ("Garlic Bread", null, 149.00m, DishCategory.Starter, true, Veg),
            ("Tiramisu", "Contains egg", 249.00m, DishCategory.Dessert, true, NonVeg));


        db.Customers.AddRange(
            Customer.SignUp("Asha Verma", Email.Create("asha.verma@example.com"), "9876543210", now.AddDays(-80)),
            Customer.SignUp("Rohan Mehta", Email.Create("rohan.mehta@example.com"), "9123456780", now.AddDays(-40)),
            Customer.SignUp("Priya Nair", Email.Create("priya.nair@example.com"), "9988776655", now.AddDays(-5)));

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        logger.LogInformation("Sample data inserted: {Restaurants} restaurants, {Customers} customers", 5, 3);
    }

    private static void AddDishes(QuickBiteDbContext db, Restaurant restaurant,
        params (string Name, string? Description, decimal Price, DishCategory Category, bool Available, bool Vegetarian)[] dishes)
    {
        foreach (var (name, description, price, category, available, vegetarian) in dishes)
        {
            var dish = Dish.Create(restaurant.Id, name, description, Money.Inr(price), category, vegetarian);
            dish.SetAvailability(available);
            db.Dishes.Add(dish);
        }
    }
}
