using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Application.Abstractions;
using QuickBite.Infrastructure.Persistence;

namespace QuickBite.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "QuickBite";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContext<QuickBiteDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IQuickBiteDbContext>(sp => sp.GetRequiredService<QuickBiteDbContext>());

        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        return services;
    }
}
