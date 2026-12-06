using Microsoft.EntityFrameworkCore;
using SmartQueue.Application.Entities;

namespace SmartQueue.Infrastructure.Persistence;

public class QueueDbContext(
    DbContextOptions<QueueDbContext> options)
    : DbContext(options)
{
    public DbSet<QueueEntry> QueueEntries => Set<QueueEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(QueueDbContext).Assembly);
    }
}
