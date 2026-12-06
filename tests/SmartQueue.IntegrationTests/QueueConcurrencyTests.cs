using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartQueue.Application.DTOs;
using SmartQueue.Infrastructure.Persistence;
using SmartQueue.IntegrationTests.Infrastructure;

namespace SmartQueue.IntegrationTests;

[Collection(nameof(PostgreSqlCollection))]
public sealed class QueueConcurrencyTests(PostgreSqlFixture postgres)
{
    private const string Queue = "/api/queue";
    private const int ParallelCallers = 8;

    [Fact]
    public async Task Next_WithOneWaitingEntry_ReturnsOneSuccessfulClaim()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = CreateClient(api);
        var waiting = await AddAsync(client, "Only customer");
        var expected = waiting with { Status = "Serving", Position = null };

        var replies = await StartTogetherAsync(ParallelCallers, _ => NextAsync(client));

        var claimed = Assert.Single(replies, reply => reply.Status == HttpStatusCode.OK);
        Assert.Equal(expected, claimed.Entry);
        Assert.Equal(ParallelCallers - 1, replies.Count(reply => reply.Status == HttpStatusCode.NoContent));
        Assert.Equal(expected, await GetEntryAsync(client, waiting.Id));
        Assert.Empty(await GetWaitingAsync(client));
    }

    [Fact]
    public async Task Next_WithMoreCallersThanWaitingEntries_NeverReturnsDuplicateIds()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = CreateClient(api);
        var waiting = new List<QueueEntryResponse>();
        for (var i = 0; i < 5; i++)
            waiting.Add(await AddAsync(client, $"Customer {i}"));

        var replies = await StartTogetherAsync(12, _ => NextAsync(client));
        var expected = waiting.ToDictionary(entry => entry.Id,
            entry => entry with { Status = "Serving", Position = null });
        var claimedIds = new HashSet<long>();

        foreach (var reply in replies)
        {
            if (reply.Status != HttpStatusCode.NoContent)
                RecordClaim(reply, expected, claimedIds);
        }
        Assert.NotEmpty(claimedIds);

        // A request may have skipped a row locked by another request. Drain after the race.
        var remainingCount = waiting.Count - claimedIds.Count;
        for (var i = 0; i < remainingCount; i++)
            RecordClaim(await NextAsync(client), expected, claimedIds);

        Assert.Equal(waiting.Count, claimedIds.Count);
        Assert.Equal(HttpStatusCode.NoContent, (await NextAsync(client)).Status);
        Assert.Empty(await GetWaitingAsync(client));
        foreach (var entry in expected.Values)
            Assert.Equal(entry, await GetEntryAsync(client, entry.Id));
    }

    [Fact]
    public async Task Next_SkipsLockedOldestRow_AndClaimsItAfterRollback()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = CreateClient(api);
        var oldest = await AddAsync(client, "Oldest customer");
        var later = await AddAsync(client, "Later customer");

        await using (var scope = api.Services.CreateAsyncScope())
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var db = scope.ServiceProvider.GetRequiredService<QueueDbContext>();
            var connection = Assert.IsType<NpgsqlConnection>(db.Database.GetDbConnection());
            await connection.OpenAsync(timeout.Token);
            await using var transaction = await connection.BeginTransactionAsync(timeout.Token);
            await using var command = new NpgsqlCommand(
                "SELECT id FROM queue_entries WHERE id = @id FOR UPDATE", connection, transaction);
            command.Parameters.AddWithValue("id", oldest.Id);
            Assert.Equal(oldest.Id, Assert.IsType<long>(await command.ExecuteScalarAsync(timeout.Token)));

            var skipped = await NextAsync(client);
            Assert.Equal(HttpStatusCode.OK, skipped.Status);
            Assert.Equal(later with { Status = "Serving", Position = null }, skipped.Entry);
            Assert.Equal(HttpStatusCode.NoContent, (await NextAsync(client)).Status);
            Assert.Equal(oldest, await GetEntryAsync(client, oldest.Id));

            await transaction.RollbackAsync(timeout.Token);
        }

        var released = await NextAsync(client);
        Assert.Equal(HttpStatusCode.OK, released.Status);
        Assert.Equal(oldest with { Status = "Serving", Position = null }, released.Entry);
    }

    [Fact]
    public async Task NextAndCancel_WithOneWaitingEntry_AllowOnlyOneTransition()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = CreateClient(api);
        var waiting = await AddAsync(client, "Contested customer");

        var replies = await StartTogetherAsync(2, index => index == 0
            ? NextAsync(client)
            : ReadTransitionAsync(client.DeleteAsync($"{Queue}/{waiting.Id}")));

        var next = replies[0];
        var cancel = replies[1];
        var final = await GetEntryAsync(client, waiting.Id);
        if (next.Status == HttpStatusCode.OK)
        {
            Assert.Equal(HttpStatusCode.Conflict, cancel.Status);
            Assert.Equal(waiting with { Status = "Serving", Position = null }, next.Entry);
            Assert.Equal(next.Entry, final);
        }
        else
        {
            Assert.Equal(HttpStatusCode.NoContent, next.Status);
            Assert.Equal(HttpStatusCode.NoContent, cancel.Status);
            Assert.Equal(waiting with { Status = "Cancelled", Position = null }, final);
        }
    }

    [Theory]
    [InlineData(false, "Cancelled")]
    [InlineData(true, "Completed")]
    public async Task TerminalTransition_RepeatedInParallel_IsIdempotent(bool complete, string status)
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = CreateClient(api);
        var waiting = await AddAsync(client, "Customer");
        if (complete)
            Assert.Equal(HttpStatusCode.OK, (await NextAsync(client)).Status);

        var path = $"{Queue}/{waiting.Id}";
        var replies = await StartTogetherAsync(ParallelCallers, _ => ReadTransitionAsync(complete
            ? client.PostAsync($"{path}/complete", null)
            : client.DeleteAsync(path)));

        var expectedEntry = waiting with { Status = status, Position = null };
        var expectedReply = complete
            ? new TransitionReply(HttpStatusCode.OK, expectedEntry)
            : new TransitionReply(HttpStatusCode.NoContent, null);
        Assert.All(replies, reply => Assert.Equal(expectedReply, reply));
        Assert.Equal(expectedEntry, await GetEntryAsync(client, waiting.Id));
    }

    [Fact]
    public async Task ReadsDuringParallelClaims_KeepEachResponseInternallyConsistent()
    {
        await using var api = await postgres.CreateApiAsync();
        using var client = CreateClient(api);
        var waiting = new List<QueueEntryResponse>();
        for (var i = 0; i < 6; i++)
            waiting.Add(await AddAsync(client, $"Customer {i}"));

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var claims = QueueRequests(start.Task, 3, _ => NextAsync(client));
        var details = QueueRequests(start.Task, waiting.Count, index => GetEntryAsync(client, waiting[index].Id));
        var lists = QueueRequests(start.Task, 4, _ => GetWaitingAsync(client));
        start.SetResult();
        await Task.WhenAll(Task.WhenAll(claims), Task.WhenAll(details), Task.WhenAll(lists));

        var claimReplies = await Task.WhenAll(claims);
        Assert.Contains(claimReplies, reply => reply.Status == HttpStatusCode.OK);
        Assert.All(claimReplies, reply => Assert.True(reply.Status is HttpStatusCode.OK or HttpStatusCode.NoContent,
            $"Unexpected call-next status: {reply.Status}."));
        foreach (var (entry, original) in (await Task.WhenAll(details)).Zip(waiting))
        {
            Assert.Equal(original.Id, entry.Id);
            if (entry.Status == "Waiting")
                Assert.InRange(Assert.IsType<long>(entry.Position), 1L, original.Position!.Value);
            else
                Assert.Equal(original with { Status = "Serving", Position = null }, entry);
        }

        foreach (var list in await Task.WhenAll(lists))
        {
            var ids = list.Select(entry => entry.Id).ToArray();
            Assert.Equal(ids.Distinct().Order(), ids);
            for (var i = 0; i < list.Length; i++)
            {
                Assert.Equal("Waiting", list[i].Status);
                Assert.Equal((long)i + 1, list[i].Position);
            }
        }
    }

    private static void RecordClaim(TransitionReply reply, Dictionary<long, QueueEntryResponse> expected,
        HashSet<long> claimedIds)
    {
        Assert.Equal(HttpStatusCode.OK, reply.Status);
        var entry = Assert.IsType<QueueEntryResponse>(reply.Entry);
        Assert.True(expected.TryGetValue(entry.Id, out var expectedEntry), $"Unexpected claim ID {entry.Id}.");
        Assert.Equal(expectedEntry, entry);
        Assert.True(claimedIds.Add(entry.Id), $"ID {entry.Id} was claimed more than once.");
    }

    private static HttpClient CreateClient(QueueApiFactory api)
    {
        var client = api.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(8);
        return client;
    }

    private static async Task<QueueEntryResponse> AddAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync(Queue, new CreateQueueEntryRequest(name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Assert.IsType<QueueEntryResponse>(await response.Content.ReadFromJsonAsync<QueueEntryResponse>());
    }

    private static async Task<QueueEntryResponse> GetEntryAsync(HttpClient client, long id)
    {
        var entry = await client.GetFromJsonAsync<QueueEntryResponse>($"{Queue}/{id}");
        return Assert.IsType<QueueEntryResponse>(entry);
    }

    private static async Task<QueueEntryResponse[]> GetWaitingAsync(HttpClient client)
    {
        var entries = await client.GetFromJsonAsync<QueueEntryResponse[]>(Queue);
        return Assert.IsType<QueueEntryResponse[]>(entries);
    }

    private static Task<TransitionReply> NextAsync(HttpClient client) =>
        ReadTransitionAsync(client.PostAsync($"{Queue}/next", null));

    private static async Task<TransitionReply> ReadTransitionAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        var entry = response.StatusCode == HttpStatusCode.OK
            ? Assert.IsType<QueueEntryResponse>(await response.Content.ReadFromJsonAsync<QueueEntryResponse>())
            : null;
        return new TransitionReply(response.StatusCode, entry);
    }

    private static Task<T>[] QueueRequests<T>(Task start, int count, Func<int, Task<T>> request) =>
        Enumerable.Range(0, count).Select(async index =>
        {
            await start;
            return await request(index);
        }).ToArray();

    private static async Task<T[]> StartTogetherAsync<T>(int count, Func<int, Task<T>> request)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = QueueRequests(start.Task, count, request);
        start.SetResult();
        return await Task.WhenAll(tasks);
    }

    private sealed record TransitionReply(HttpStatusCode Status, QueueEntryResponse? Entry);
}
