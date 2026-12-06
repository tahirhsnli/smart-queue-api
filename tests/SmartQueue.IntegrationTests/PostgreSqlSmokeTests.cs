using System.Net;
using System.Net.Http.Json;
using SmartQueue.Application.DTOs;
using SmartQueue.IntegrationTests.Infrastructure;

namespace SmartQueue.IntegrationTests;

[Collection(nameof(PostgreSqlCollection))]
public sealed class PostgreSqlSmokeTests(PostgreSqlFixture postgres)
{
    [Fact]
    public async Task ApiStartsWithMigrationsAndIsolatesDataBetweenDatabases()
    {
        await using var firstApi = await postgres.CreateApiAsync();
        using var firstClient = firstApi.CreateClient();
        using var created = await firstClient.PostAsJsonAsync(
            "/api/queue", new CreateQueueEntryRequest("Smoke test customer"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        await using var secondApi = await postgres.CreateApiAsync();
        using var secondClient = secondApi.CreateClient();
        using var response = await secondClient.GetAsync("/api/queue");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var entries = await response.Content.ReadFromJsonAsync<QueueEntryResponse[]>();
        Assert.NotNull(entries);
        Assert.Empty(entries);
    }
}
