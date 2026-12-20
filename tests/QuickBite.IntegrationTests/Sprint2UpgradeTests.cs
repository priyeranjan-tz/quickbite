using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using QuickBite.Domain.Enums;
using QuickBite.Infrastructure.Persistence;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>
/// "Treat Sprint 1 as already live in production: the existing database and its data must be upgraded, never recreated."
/// These tests build a database exactly as Sprint 1 left it, fill it with data, then apply the Sprint 2 migrations on top.
/// </summary>
[Collection(ApiCollection.Name)]
public class Sprint2UpgradeTests(ApiFactory factory)
{
    private const string Sprint1LastMigration = "AddCustomersAndOrders";

    private async Task<(QuickBiteDbContext Db, NpgsqlConnection Conn, string Name)> NewSprint1DatabaseAsync()
    {
        var name = $"upgrade_{Guid.NewGuid():N}";
        await using (var admin = new NpgsqlConnection(factory.ConnectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await create.ExecuteNonQueryAsync();
        }

        var cs = new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = name, Pooling = false }.ConnectionString;
        var db = new QuickBiteDbContext(new DbContextOptionsBuilder<QuickBiteDbContext>().UseNpgsql(cs).Options);

        // Bring the empty database to the Sprint 1 schema only.
        var migrations = db.GetService<IMigrationsAssembly>().Migrations.Keys;
        var sprint1 = migrations.Single(m => m.EndsWith("_" + Sprint1LastMigration, StringComparison.Ordinal));
        await db.GetService<IMigrator>().MigrateAsync(sprint1);

        var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        return (db, conn, name);
    }

    private static async Task<int> InsertAsync(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql + " RETURNING \"Id\"", conn);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    private static async Task ExecAsync(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Rows written exactly the way Sprint 1 code wrote them (no vegetarian flag, no cancellation columns).</summary>
    private static async Task<(int RestaurantId, int DishId, int PlacedOrderId, int CancelledOrderId)> InsertSprint1DataAsync(NpgsqlConnection conn)
    {
        var restaurant = await InsertAsync(conn, "INSERT INTO restaurants (\"Name\", \"City\", \"IsOpen\", \"JoinedAt\") VALUES ('Legacy Kitchen', 'Pune', true, now())");
        var dish = await InsertAsync(conn, $"INSERT INTO dishes (\"RestaurantId\", \"Name\", \"Description\", \"Price\", \"Category\", \"IsAvailable\") VALUES ({restaurant}, 'Legacy Thali', 'old', 250.00, 'MainCourse', true)");
        await InsertAsync(conn, $"INSERT INTO dishes (\"RestaurantId\", \"Name\", \"Description\", \"Price\", \"Category\", \"IsAvailable\") VALUES ({restaurant}, 'Legacy Salad', NULL, 99.00, 'Starter', false)");
        var customer = await InsertAsync(conn, "INSERT INTO customers (\"FullName\", \"Email\", \"EmailNormalized\", \"Phone\", \"JoinedAt\") VALUES ('Old Customer', 'Old@Example.com', 'old@example.com', '9876543210', now())");

        async Task<int> Order(string status)
        {
            var id = await InsertAsync(conn,
                $"INSERT INTO orders (\"CustomerId\", \"RestaurantId\", \"Status\", \"Subtotal\", \"DeliveryFee\", \"Total\", \"PlacedAt\", \"StatusChangedAt\") " +
                $"VALUES ({customer}, {restaurant}, '{status}', 250.00, 40.00, 290.00, now(), now())");
            await ExecAsync(conn,
                $"INSERT INTO order_items (\"OrderId\", \"DishId\", \"DishName\", \"UnitPrice\", \"Quantity\", \"LineTotal\") VALUES ({id}, {dish}, 'Legacy Thali', 250.00, 1, 250.00)");
            return id;
        }

        return (restaurant, dish, await Order("Placed"), await Order("Cancelled"));
    }

    [Fact]
    public async Task US15_existing_dishes_survive_the_upgrade_and_are_treated_as_not_vegetarian()
    {
        var (db, conn, _) = await NewSprint1DatabaseAsync();
        await using var _db = db; await using var _conn = conn;
        var (restaurantId, _, _, _) = await InsertSprint1DataAsync(conn);

        await db.Database.MigrateAsync();                                   // Sprint 2 migrations, on top of live data

        var dishes = await db.Dishes.AsNoTracking().Where(d => d.RestaurantId == restaurantId).OrderBy(d => d.Id).ToListAsync();
        Assert.Equal(new[] { "Legacy Thali", "Legacy Salad" }, dishes.Select(d => d.Name));   // no data lost
        Assert.Equal(new[] { 250.00m, 99.00m }, dishes.Select(d => d.Price));
        Assert.Equal(new[] { true, false }, dishes.Select(d => d.IsAvailable));
        Assert.All(dishes, d => Assert.False(d.IsVegetarian));                               // AC2
    }
}
