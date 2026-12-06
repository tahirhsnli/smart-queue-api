using SmartQueue.Application.Entities;
using SmartQueue.Application.Enums;
using SmartQueue.Application.Exceptions;

namespace SmartQueue.UnitTests.Entities;

public class QueueEntryTests
{
    [Fact]
    public void Create_WithValidName_ShouldInitializeCorrectly()
    {
        // Arrange
        var name = "Ali";

        // Act
        var entry = new QueueEntry(name);

        // Assert
        Assert.Equal(name, entry.Name);
        Assert.Equal(QueueStatus.Waiting, entry.Status);
        Assert.Equal(0L, entry.Id);
        Assert.Equal(DateTimeKind.Utc, entry.CreatedAt.Kind);
    }
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithInvalidName_ShouldThrowException(string? name)
    {
        Assert.Throws<InvalidQueueNameException>(
            () => new QueueEntry(name!));
    }
    [Fact]
    public void Create_WithWhitespace_ShouldTrimName()
    {
        var entry = new QueueEntry("  Ali  ");

        Assert.Equal("Ali", entry.Name);
    }
    [Fact]
    public void Create_With100Characters_ShouldSucceed()
    {
        var name = new string('a', 100);

        var entry = new QueueEntry(name);

        Assert.Equal(100, entry.Name.Length);
    }

    [Fact]
    public void Create_With101Characters_ShouldThrowException()
    {
        var name = new string('a', 101);

        Assert.Throws<InvalidQueueNameException>(
            () => new QueueEntry(name));
    }
    [Fact]
    public void StartServing_WhenWaiting_ShouldChangeStatus()
    {
        var entry = new QueueEntry("Ali");

        entry.StartServing();

        Assert.Equal(QueueStatus.Serving, entry.Status);
    }

    [Fact]
    public void Complete_WhenServing_ShouldChangeStatus()
    {
        var entry = new QueueEntry("Ali");
        entry.StartServing();

        entry.Complete();

        Assert.Equal(QueueStatus.Completed, entry.Status);
    }

    [Fact]
    public void Cancel_WhenWaiting_ShouldChangeStatus()
    {
        var entry = new QueueEntry("Ali");

        entry.Cancel();

        Assert.Equal(QueueStatus.Cancelled, entry.Status);
    }
    [Fact]
    public void Complete_WhenWaiting_ShouldThrowException()
    {
        var entry = new QueueEntry("Ali");

        Assert.Throws<InvalidOperationException>(
            () => entry.Complete());

        Assert.Equal(QueueStatus.Waiting, entry.Status);
    }

    [Fact]
    public void Cancel_WhenServing_ShouldThrowException()
    {
        var entry = new QueueEntry("Ali");
        entry.StartServing();

        Assert.Throws<InvalidOperationException>(
            () => entry.Cancel());

        Assert.Equal(QueueStatus.Serving, entry.Status);
    }

    [Fact]
    public void StartServing_WhenAlreadyServing_ShouldThrowException()
    {
        var entry = new QueueEntry("Ali");
        entry.StartServing();

        Assert.Throws<InvalidOperationException>(
            () => entry.StartServing());

        Assert.Equal(QueueStatus.Serving, entry.Status);
    }
    [Fact]
    public void Complete_WhenAlreadyCompleted_ShouldRemainCompleted()
    {
        var entry = new QueueEntry("Ali");
        entry.StartServing();
        entry.Complete();

        entry.Complete();

        Assert.Equal(QueueStatus.Completed, entry.Status);
    }

    [Fact]
    public void Cancel_WhenAlreadyCancelled_ShouldRemainCancelled()
    {
        var entry = new QueueEntry("Ali");
        entry.Cancel();

        entry.Cancel();

        Assert.Equal(QueueStatus.Cancelled, entry.Status);
    }
}
