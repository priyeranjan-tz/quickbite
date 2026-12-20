using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace QuickBite.IntegrationTests.Infrastructure;

/// <summary>Counts SQL commands so a test can prove "one query, not one per dish" (US-11 AC3).</summary>
public sealed class SqlCommandCounter : DbCommandInterceptor
{
    private int _count;
    public int Count => Volatile.Read(ref _count);
    public void Reset() => Interlocked.Exchange(ref _count, 0);

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }
}

/// <summary>
/// Starts a throw-away PostgreSQL in Docker (Testcontainers) and the real API on top of it, with the real
/// migrations applied - so integration tests exercise exactly what production runs, not an in-memory fake.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("quickbite_tests")
        .WithUsername("quickbite")
        .WithPassword("quickbite")
        .Build();

    public SqlCommandCounter SqlCounter { get; } = new();

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync() => await _postgres.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" (not Development) so the sample-data seeder and dev-only endpoints stay out of the way.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:QuickBite", ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedSampleData", "false");

        builder.ConfigureServices(services =>
            services.ConfigureDbContext<QuickBiteDbContext>(options => options.AddInterceptors(SqlCounter)));
    }

    /// <summary>A client plus the guarantee that the app really talks to the test container, never to a dev database.</summary>
    public HttpClient CreateApiClient()
    {
        var client = CreateClient();
        using var scope = Services.CreateScope();
        var actual = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>().Database.GetConnectionString();
        if (actual != ConnectionString)
            throw new InvalidOperationException("The API under test is not using the Testcontainers database.");
        return client;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => DisposeAsync();
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}

