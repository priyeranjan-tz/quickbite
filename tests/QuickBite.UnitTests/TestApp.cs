using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuickBite.Application;
using QuickBite.Application.Abstractions;
using QuickBite.Application.Customers;
using QuickBite.Application.Menu;
using QuickBite.Application.Orders;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;
using QuickBite.Infrastructure.Persistence;

namespace QuickBite.UnitTests;

/// <summary>
/// The real Application layer (handlers, event handlers, options) wired to fakes of every port, in one DI scope.
/// Resolve a handler with <see cref="Get{T}"/>; arrange and inspect the "database" through <see cref="Store"/>.
/// The real <c>DomainEventDispatcher</c> is used, so events recorded by aggregates reach the real logging handlers.
/// </summary>
internal sealed class TestApp : IDisposable
{
    private readonly ServiceProvider _root;
    private readonly IServiceScope _scope;

    public FixedTimeProvider Clock { get; } = new(TestData.Now);
    public CapturingLoggerProvider Logs { get; } = new();
    public FakeStore Store { get; } = new();

    /// <param name="settings">Configuration overrides, e.g. <c>["Delivery:Fee"] = "99"</c>.</param>
    /// <param name="configureServices">Extra registrations, e.g. an additional domain event handler.</param>
    public TestApp(Dictionary<string, string?>? settings = null, Action<IServiceCollection>? configureServices = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? []).Build();

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(Logs));
        services.AddApplication(configuration);
        services.AddSingleton<TimeProvider>(Clock); // registered after AddApplication, so it replaces the system clock

        services.AddSingleton(Store);
        services.AddScoped<IUnitOfWork, FakeUnitOfWork>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<IRestaurantRepository, FakeRestaurantRepository>();
        services.AddScoped<IDishRepository, FakeDishRepository>();
        services.AddScoped<ICustomerRepository, FakeCustomerRepository>();
        services.AddScoped<IOrderRepository, FakeOrderRepository>();
        services.AddScoped<FakeQueries>();
        services.AddScoped<IRestaurantQueries>(sp => sp.GetRequiredService<FakeQueries>());
        services.AddScoped<IMenuQueries>(sp => sp.GetRequiredService<FakeQueries>());
        services.AddScoped<ICustomerQueries>(sp => sp.GetRequiredService<FakeQueries>());
        services.AddScoped<IOrderQueries>(sp => sp.GetRequiredService<FakeQueries>());
        configureServices?.Invoke(services);

        _root = services.BuildServiceProvider();
        _scope = _root.CreateScope();
    }

    public T Get<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    public void Dispose()
    {
        _scope.Dispose();
        _root.Dispose();
    }
}

/// <summary>One captured log call, with the structured values behind the message template.</summary>
internal sealed record LogEntry(
    LogLevel Level, string Category, string Message, string Template, IReadOnlyDictionary<string, object?> Properties, Exception? Exception);

internal sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();

    public IReadOnlyList<LogEntry> Entries => _entries.ToArray();

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, _entries);

    public void Dispose() { }

    private sealed class CapturingLogger(string category, ConcurrentQueue<LogEntry> sink) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var properties = new Dictionary<string, object?>();
            if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
                foreach (var (key, value) in pairs)
                    properties[key] = value;

            var template = properties.TryGetValue("{OriginalFormat}", out var format) ? format?.ToString() ?? "" : "";
            sink.Enqueue(new LogEntry(logLevel, category, formatter(state, exception), template, properties, exception));
        }
    }
}
