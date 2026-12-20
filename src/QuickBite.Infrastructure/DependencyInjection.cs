using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
using QuickBite.Infrastructure.Persistence.Queries;
using QuickBite.Infrastructure.Persistence.Repositories;

namespace QuickBite.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "QuickBite";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContext<QuickBiteDbContext>(options => options.UseNpgsql(connectionString));
        services.AddPersistencePorts();

        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        return services;
    }

    /// <summary>
    /// Registers the implementations of the ports Domain and Application define (unit of work, event dispatcher,
    /// repositories, queries) on top of whatever <see cref="QuickBiteDbContext"/> registration is already there.
    /// Separate from <see cref="AddInfrastructure"/> so tests can run the same wiring against an in-memory database.
    /// </summary>
    internal static IServiceCollection AddPersistencePorts(this IServiceCollection services)
    {
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<QuickBiteDbContext>());
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        services.AddScoped<IRestaurantRepository, RestaurantRepository>();
        services.AddScoped<IDishRepository, DishRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();

        services.AddScoped<IRestaurantQueries, RestaurantQueries>();
        services.AddScoped<IMenuQueries, MenuQueries>();
        services.AddScoped<ICustomerQueries, CustomerQueries>();
        services.AddScoped<IOrderQueries, OrderQueries>();
        return services;
    }
}
