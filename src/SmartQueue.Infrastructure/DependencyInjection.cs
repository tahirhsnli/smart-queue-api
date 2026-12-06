using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartQueue.Application.Interfaces;
using SmartQueue.Infrastructure.Persistence;
using SmartQueue.Infrastructure.Persistence.Repositories;

namespace SmartQueue.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration
            .GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Database connection string is missing.");

        services.AddDbContext<QueueDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IQueueRepository, QueueRepository>();

        return services;
    }
}
