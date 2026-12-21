using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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

/// <summary>One log call made by the API under test, with the structured values behind the message template.</summary>
public sealed record CapturedLog(
    LogLevel Level, string Category, string Message, IReadOnlyDictionary<string, object?> Properties, Exception? Exception)
{
    public T? Get<T>(string name) => Properties.TryGetValue(name, out var value) && value is T typed ? typed : default;
}

/// <summary>Keeps every log entry the API writes so tests can assert on what was (and was not) logged.</summary>
public sealed class LogCapture : ILoggerProvider
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<CapturedLog> _entries = new();

    public IReadOnlyList<CapturedLog> Entries => _entries.ToArray();

    public ILogger CreateLogger(string categoryName) => new CaptureLogger(categoryName, _entries);

    public void Dispose() { }

    private sealed class CaptureLogger(string category, System.Collections.Concurrent.ConcurrentQueue<CapturedLog> sink) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var properties = new Dictionary<string, object?>();
            if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
                foreach (var (key, value) in pairs)
                    properties[key] = value;
            sink.Enqueue(new CapturedLog(logLevel, category, formatter(state, exception), properties, exception));
        }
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
    public LogCapture Logs { get; } = new();

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync() => await _postgres.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" (not Development) so the sample-data seeder and dev-only endpoints stay out of the way.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:QuickBite", ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedSampleData", "false");
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:4200");

        builder.ConfigureServices(services =>
            services.ConfigureDbContext<QuickBiteDbContext>(options => options.AddInterceptors(SqlCounter)));
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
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

