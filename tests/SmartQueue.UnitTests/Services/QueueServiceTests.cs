using SmartQueue.Application.DTOs;
using SmartQueue.Application.Entities;
using SmartQueue.Application.Enums;
using SmartQueue.Application.Exceptions;
using SmartQueue.Application.Interfaces;
using SmartQueue.Application.Models;
using SmartQueue.Application.Services;

namespace SmartQueue.UnitTests.Services;

public sealed class QueueServiceTests
{
    [Theory]
    [InlineData(QueueStatus.Waiting, 4L)]
    [InlineData(QueueStatus.Serving, null)]
    public async Task AddAsync_ReturnsStatusAndPositionFromTheSnapshotAfterInsert(QueueStatus status, long? position)
    {
        using var cancellation = new CancellationTokenSource();
        QueueEntry? inserted = null;
        var repository = new QueueRepositoryStub
        {
            Add = (entry, token) =>
            {
                Assert.Equal(cancellation.Token, token);
                Assert.Equal("Ali", entry.Name);
                Assert.Equal(QueueStatus.Waiting, entry.Status);
                inserted = entry;
                return Task.FromResult(entry);
            },
            ReadDetails = (id, token) =>
            {
                var entry = Assert.IsType<QueueEntry>(inserted);
                Assert.Equal(entry.Id, id);
                Assert.Equal(cancellation.Token, token);
                return Task.FromResult<QueueEntryDetails?>(new(id, entry.Name, entry.CreatedAt, status, position));
            }
        };

        var result = await new QueueService(repository).AddAsync(new("  Ali  "), cancellation.Token);

        var entry = Assert.IsType<QueueEntry>(inserted);
        Assert.Equal(new QueueEntryResponse(entry.Id, entry.Name, entry.CreatedAt, status.ToString(), position), result);
    }

    [Fact]
    public async Task CancelAsync_WhenConditionalUpdateSucceeds_SkipsTheRead()
    {
        long? cancelledId = null;
        var repository = new QueueRepositoryStub
        {
            Cancel = id =>
            {
                cancelledId = id;
                return true;
            }
        };

        await new QueueService(repository).CancelAsync(42);

        Assert.Equal(42L, cancelledId);
    }

    [Fact]
    public async Task CancelAsync_WhenAnotherRequestAlreadyCancelledTheEntry_Succeeds()
    {
        const long id = 42;
        var entry = new QueueEntry("Ali");
        var wasRead = false;
        var repository = new QueueRepositoryStub
        {
            Cancel = requestedId =>
            {
                Assert.Equal(id, requestedId);
                entry.Cancel();
                return false;
            },
            Read = requestedId =>
            {
                Assert.Equal(id, requestedId);
                Assert.Equal(QueueStatus.Cancelled, entry.Status);
                wasRead = true;
                return entry;
            }
        };

        await new QueueService(repository).CancelAsync(id);

        Assert.True(wasRead);
    }

    [Fact]
    public async Task CompleteAsync_WhenAnotherRequestCompletesBeforeTheRead_ReturnsTheCompletedSnapshot()
    {
        var entry = new QueueEntry("Ali");
        entry.StartServing();
        var repository = new QueueRepositoryStub
        {
            Complete = _ =>
            {
                entry.Complete();
                return false;
            },
            Read = _ => entry
        };

        var result = await new QueueService(repository).CompleteAsync(entry.Id);

        Assert.Equal(new QueueEntryResponse(entry.Id, entry.Name, entry.CreatedAt, "Completed", null), result);
    }

    [Fact]
    public async Task CompleteAsync_WhenEntryBecomesServingAfterFailedUpdate_StillReturnsConflict()
    {
        var entry = new QueueEntry("Ali");
        var repository = new QueueRepositoryStub
        {
            Complete = _ =>
            {
                entry.StartServing();
                return false;
            },
            Read = _ => entry
        };

        await Assert.ThrowsAsync<ConflictException>(() => new QueueService(repository).CompleteAsync(entry.Id));
        Assert.Equal(QueueStatus.Serving, entry.Status);
    }

    [Fact]
    public async Task CallNextAsync_WhenRepositoryReturnsNoEntry_PropagatesTokenAndReturnsNull()
    {
        using var cancellation = new CancellationTokenSource();
        var repository = new QueueRepositoryStub
        {
            Next = token =>
            {
                Assert.Equal(cancellation.Token, token);
                return Task.FromResult<QueueEntry?>(null);
            }
        };

        Assert.Null(await new QueueService(repository).CallNextAsync(cancellation.Token));
    }

    private sealed class QueueRepositoryStub : IQueueRepository
    {
        public Func<QueueEntry, CancellationToken, Task<QueueEntry>>? Add { get; init; }
        public Func<long, QueueEntry?>? Read { get; init; }
        public Func<long, CancellationToken, Task<QueueEntryDetails?>>? ReadDetails { get; init; }
        public Func<CancellationToken, Task<QueueEntry?>>? Next { get; init; }
        public Func<long, bool>? Cancel { get; init; }
        public Func<long, bool>? Complete { get; init; }

        public Task<QueueEntry> AddAsync(QueueEntry entry, CancellationToken cancellationToken) =>
            (Add ?? throw Unexpected(nameof(AddAsync)))(entry, cancellationToken);

        public Task<QueueEntry?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult((Read ?? throw Unexpected(nameof(GetByIdAsync)))(id));

        public Task<IReadOnlyList<QueueEntry>> GetWaitingAsync(CancellationToken cancellationToken) =>
            throw Unexpected(nameof(GetWaitingAsync));

        public Task<QueueEntryDetails?> GetDetailsAsync(long id, CancellationToken cancellationToken) =>
            (ReadDetails ?? throw Unexpected(nameof(GetDetailsAsync)))(id, cancellationToken);

        public Task<QueueEntry?> CallNextAsync(CancellationToken cancellationToken) =>
            (Next ?? throw Unexpected(nameof(CallNextAsync)))(cancellationToken);

        public Task<bool> CancelAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult((Cancel ?? throw Unexpected(nameof(CancelAsync)))(id));

        public Task<bool> CompleteAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult((Complete ?? throw Unexpected(nameof(CompleteAsync)))(id));

        private static InvalidOperationException Unexpected(string method) => new($"Unexpected repository call: {method}");
    }
}
