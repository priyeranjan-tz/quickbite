using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Application.Abstractions;
using QuickBite.Application.Orders;

namespace QuickBite.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);

        // Delivery fee and free-delivery threshold are configuration, validated when the app starts.
        services.AddOptions<DeliveryFeeOptions>()
            .Bind(configuration.GetSection(DeliveryFeeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var concreteTypes = typeof(DependencyInjection).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false });

        foreach (var type in concreteTypes)
        {
            // Use-case handlers: PlaceOrderHandler, CancelOrderHandler, ... (one per use case, injected as themselves).
            if (type.Name.EndsWith("Handler", StringComparison.Ordinal))
                services.AddScoped(type);

            // Domain event handlers, registered under the event they handle so the dispatcher can find them.
            foreach (var contract in type.GetInterfaces()
                         .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)))
                services.AddScoped(contract, type);
        }

        return services;
    }
}
