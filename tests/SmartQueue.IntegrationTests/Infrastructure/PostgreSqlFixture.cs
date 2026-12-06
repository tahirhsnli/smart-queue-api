using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartQueue.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace SmartQueue.IntegrationTests.Infrastructure;

[CollectionDefinition(nameof(PostgreSqlCollection))]
public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlFixture> { }

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("postgres")
        .WithUsername("smartqueue_test")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    public async Task InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        await _container.StartAsync(timeout.Token);
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    internal async Task<QueueApiFactory> CreateApiAsync()
    {
        var connection = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"smartqueue_test_{Guid.NewGuid():N}",
            Pooling = false
        };
        var factory = new QueueApiFactory(connection.ConnectionString);

        try
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<QueueDbContext>().Database;

            if (database.GetConnectionString() != connection.ConnectionString)
            {
                throw new InvalidOperationException("The test API is not configured for its isolated database.");
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await database.MigrateAsync(timeout.Token);
            return factory;
        }
        catch
        {
            await factory.DisposeAsync();
            throw;
        }
    }
}
