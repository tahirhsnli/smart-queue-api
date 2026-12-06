using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SmartQueue.Application.DTOs;
using SmartQueue.Application.Interfaces;
using SmartQueue.IntegrationTests.Infrastructure;

namespace SmartQueue.IntegrationTests;

[Collection(nameof(PostgreSqlCollection))]
public sealed class QueueContractTests(PostgreSqlFixture postgres)
{
    private const string Queue = "/api/queue";

    [Fact]
    public async Task Create_ReturnsLocationAndTrimmedEntry_AndAllowsDuplicateNames()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = api.CreateClient();
        var name = new string('a', 100);
        var before = DateTime.UtcNow.AddSeconds(-1);

        using var response = await client.PostAsJsonAsync(Queue, new CreateQueueEntryRequest($"  {name}  "));
        var first = await ReadEntryAsync(response, HttpStatusCode.Created);
        Assert.True(first.Id > 0);
        Assert.Equal(name, first.Name);
        Assert.Equal("Waiting", first.Status);
        Assert.Equal(1L, first.Position);
        Assert.Equal(DateTimeKind.Utc, first.CreatedAt.Kind);
        Assert.InRange(first.CreatedAt, before, DateTime.UtcNow);

        var location = Assert.IsType<Uri>(response.Headers.Location);
        Assert.Equal($"{Queue}/{first.Id}", new Uri(client.BaseAddress!, location).PathAndQuery);
        using var details = await client.GetAsync(location);
        Assert.Equal(first, await ReadEntryAsync(details, HttpStatusCode.OK));

        var duplicate = await CreateAsync(client, name);
        Assert.True(duplicate.Id > first.Id);
        Assert.Equal(first.Name, duplicate.Name);
        Assert.Equal(2L, duplicate.Position);
    }

    [Theory]
    [InlineData("{}", true)]
    [InlineData("{\"name\":null}", true)]
    [InlineData("{\"name\":42}", true)]
    [InlineData("{\"name\":\"\"}", false)]
    [InlineData("{\"name\":\" \\t \"}", false)]
    [InlineData("{\"name\":\"Ali\\u0000\"}", false)]
    public async Task Create_RejectsInvalidName(string json, bool expectValidationErrors)
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = api.CreateClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(Queue, content);
        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);

        if (expectValidationErrors)
            Assert.NotEmpty(problem.GetProperty("errors").EnumerateObject());
        else
            Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("detail").GetString()));
    }

    [Fact]
    public async Task Create_RejectsNameLongerThan100CharactersAfterTrimming()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = api.CreateClient();
        using var response = await client.PostAsJsonAsync(Queue,
            new CreateQueueEntryRequest($" {new string('a', 101)} "));
        await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Empty(await GetWaitingAsync(client));
    }

    [Fact]
    public async Task WaitingListAndNext_KeepFifoAndRecalculatePositions()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = api.CreateClient();
        Assert.Empty(await GetWaitingAsync(client));
        await AssertNoContentAsync(client.PostAsync($"{Queue}/next", null));

        var first = await CreateAsync(client, "First");
        var second = await CreateAsync(client, "Second");
        var third = await CreateAsync(client, "Third");
        var fourth = await CreateAsync(client, "Fourth");
        Assert.Equal(new[] { first, second, third, fourth }, await GetWaitingAsync(client));

        await AssertNoContentAsync(client.DeleteAsync($"{Queue}/{second.Id}"));
        Assert.Equal(third with { Position = 2 }, await GetEntryAsync(client, third.Id));

        using var next = await client.PostAsync($"{Queue}/next", null);
        var firstServing = first with { Status = "Serving", Position = null };
        Assert.Equal(firstServing, await ReadEntryAsync(next, HttpStatusCode.OK));
        Assert.Equal(third with { Position = 1 }, await GetEntryAsync(client, third.Id));
        Assert.Equal(new[] { third with { Position = 1 }, fourth with { Position = 2 } },
            await GetWaitingAsync(client));

        using var anotherNext = await client.PostAsync($"{Queue}/next", null);
        Assert.Equal(third with { Status = "Serving", Position = null },
            await ReadEntryAsync(anotherNext, HttpStatusCode.OK));
        Assert.Equal(firstServing, await GetEntryAsync(client, first.Id));
    }

    [Fact]
    public async Task CancelAndComplete_EnforceTransitionsAndAreIdempotent()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = api.CreateClient();
        var first = await CreateAsync(client, "To serve");
        var second = await CreateAsync(client, "To cancel");
        var completeFirst = $"{Queue}/{first.Id}/complete";

        using var completeWaiting = await client.PostAsync(completeFirst, null);
        await ReadProblemAsync(completeWaiting, HttpStatusCode.Conflict);
        await AssertNoContentAsync(client.DeleteAsync($"{Queue}/{second.Id}"));
        await AssertNoContentAsync(client.DeleteAsync($"{Queue}/{second.Id}"));
        var cancelled = second with { Status = "Cancelled", Position = null };
        using var completeCancelled = await client.PostAsync($"{Queue}/{second.Id}/complete", null);
        await ReadProblemAsync(completeCancelled, HttpStatusCode.Conflict);
        Assert.Equal(cancelled, await GetEntryAsync(client, second.Id));

        using var next = await client.PostAsync($"{Queue}/next", null);
        Assert.Equal(first with { Status = "Serving", Position = null },
            await ReadEntryAsync(next, HttpStatusCode.OK));
        using var cancelServing = await client.DeleteAsync($"{Queue}/{first.Id}");
        await ReadProblemAsync(cancelServing, HttpStatusCode.Conflict);

        var completed = first with { Status = "Completed", Position = null };
        using var completion = await client.PostAsync(completeFirst, null);
        Assert.Equal(completed, await ReadEntryAsync(completion, HttpStatusCode.OK));
        using var repeat = await client.PostAsync(completeFirst, null);
        Assert.Equal(completed, await ReadEntryAsync(repeat, HttpStatusCode.OK));
        using var cancelCompleted = await client.DeleteAsync($"{Queue}/{first.Id}");
        await ReadProblemAsync(cancelCompleted, HttpStatusCode.Conflict);
        Assert.Equal(completed, await GetEntryAsync(client, first.Id));
    }

    [Fact]
    public async Task EntryEndpoints_ReturnProblemDetailsForMissingId()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = api.CreateClient();
        const string missing = $"{Queue}/123";

        using var details = await client.GetAsync(missing);
        using var cancel = await client.DeleteAsync(missing);
        using var complete = await client.PostAsync($"{missing}/complete", null);
        await ReadProblemAsync(details, HttpStatusCode.NotFound);
        await ReadProblemAsync(cancel, HttpStatusCode.NotFound);
        await ReadProblemAsync(complete, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnexpectedException_ReturnsGenericProblemDetailsWithoutInternalMessage(bool argumentException)
    {
        const string internalMessage = "Internal test exception marker";
        await using var api = await postgres.CreateApiAsync();
        await using var failingApi = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IQueueService>(_ => throw (argumentException
                ? new ArgumentException(internalMessage)
                : new InvalidOperationException(internalMessage)))));
        using var client = failingApi.CreateClient();

        using var response = await client.GetAsync(Queue);
        var problem = await ReadProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.Equal("An unexpected error occurred.", problem.GetProperty("detail").GetString());
        Assert.DoesNotContain(internalMessage, problem.GetRawText());
        Assert.DoesNotContain(nameof(InvalidOperationException), problem.GetRawText());
        Assert.DoesNotContain(nameof(ArgumentException), problem.GetRawText());
    }

    private static async Task<QueueEntryResponse> CreateAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync(Queue, new CreateQueueEntryRequest(name));
        return await ReadEntryAsync(response, HttpStatusCode.Created);
    }

    private static async Task<QueueEntryResponse> GetEntryAsync(HttpClient client, long id)
    {
        using var response = await client.GetAsync($"{Queue}/{id}");
        return await ReadEntryAsync(response, HttpStatusCode.OK);
    }

    private static async Task<QueueEntryResponse[]> GetWaitingAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Queue);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var entries = await response.Content.ReadFromJsonAsync<QueueEntryResponse[]>();
        return Assert.IsType<QueueEntryResponse[]>(entries);
    }

    private static async Task<QueueEntryResponse> ReadEntryAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new QueueEntryResponse(
            json.GetProperty("id").GetInt64(),
            json.GetProperty("name").GetString()!,
            json.GetProperty("createdAt").GetDateTime(),
            json.GetProperty("status").GetString()!,
            json.GetProperty("position").Deserialize<long?>());
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("title").GetString()));
        return problem;
    }

    private static async Task AssertNoContentAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }
}
