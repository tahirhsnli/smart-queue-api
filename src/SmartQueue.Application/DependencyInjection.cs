using Microsoft.Extensions.DependencyInjection;
using SmartQueue.Application.Interfaces;
using SmartQueue.Application.Services;

namespace SmartQueue.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services)
    {
        services.AddScoped<IQueueService, QueueService>();

        return services;
    }
}