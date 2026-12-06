using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartQueue.Application.Entities;

namespace SmartQueue.Infrastructure.Persistence.Configurations;

public class QueueEntryConfiguration
    : IEntityTypeConfiguration<QueueEntry>
{
    public void Configure(EntityTypeBuilder<QueueEntry> builder)
    {
        builder.ToTable("queue_entries", table =>
        {
            table.HasCheckConstraint(
                "ck_queue_entries_name",
                "length(btrim(name)) > 0");

            table.HasCheckConstraint(
                "ck_queue_entries_status",
                "status IN ('Waiting', 'Serving', 'Completed', 'Cancelled')");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .UseIdentityAlwaysColumn();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.HasIndex(x => new { x.Status, x.Id })
            .HasDatabaseName("ix_queue_entries_status_id");
    }
}
