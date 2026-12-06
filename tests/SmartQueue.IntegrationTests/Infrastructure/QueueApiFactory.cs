using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace SmartQueue.IntegrationTests.Infrastructure;

internal sealed class QueueApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    internal QueueApiFactory(string connectionString)
    {
        _connectionString = connectionString;
        ClientOptions.BaseAddress = new Uri("https://localhost");
        ClientOptions.AllowAutoRedirect = false;
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // Minimal hosting reads this value during service registration, before app configuration callbacks run.
        builder.UseEnvironment("Testing");
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _connectionString
            }));

        return base.CreateHost(builder);
    }
}
