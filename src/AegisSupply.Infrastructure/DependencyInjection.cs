using AegisSupply.Application.Orders;
using AegisSupply.Infrastructure.Persistence;
using AegisSupply.Infrastructure.Persistence.Seeding;
using AegisSupply.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AegisSupply.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAegisSupplyInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContextPool<AegisSupplyDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                postgres => postgres.UseNetTopologySuite().UseVector()));
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<DatabaseInitializer>();

        return services;
    }
}
