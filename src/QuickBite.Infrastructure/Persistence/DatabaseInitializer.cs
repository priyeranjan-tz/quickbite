using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace QuickBite.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Apply pending EF Core migrations when the API starts.</summary>
    public bool MigrateOnStartup { get; set; }

    /// <summary>Insert sample restaurants, dishes and customers if the database is empty.</summary>
    public bool SeedSampleData { get; set; }
}

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, DatabaseOptions options, CancellationToken ct = default)
    {
        if (!options.MigrateOnStartup && !options.SeedSampleData)
            return;

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        if (options.MigrateOnStartup)
        {
            var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
            if (pending.Count > 0)
                logger.LogInformation("Applying {Count} pending migration(s): {Migrations}", pending.Count, string.Join(", ", pending));

            await db.Database.MigrateAsync(ct);
        }

        if (options.SeedSampleData)
            await SampleDataSeeder.SeedAsync(db, logger, ct);
    }
}
