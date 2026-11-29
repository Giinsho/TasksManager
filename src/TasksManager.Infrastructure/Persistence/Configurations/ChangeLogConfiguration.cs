using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class ChangeLogConfiguration : IEntityTypeConfiguration<ChangeLog>
{
    public void Configure(EntityTypeBuilder<ChangeLog> builder)
    {
        builder.ToTable("ChangeLogs");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.EntityType).IsRequired().HasMaxLength(100);
        builder.Property(e => e.EntityId).IsRequired().HasMaxLength(100);
        builder.Property(e => e.ProjectId); // Unconstrained: no FK to Projects so logs survive deletion.
        builder.Property(e => e.Action).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.FieldDiffJson).IsRequired();
        builder.Property(e => e.Timestamp).IsRequired();
        builder.Property(e => e.ActorName).HasMaxLength(120);
        builder.Property(e => e.ActorId).HasMaxLength(100);

        builder.HasIndex(e => new { e.ProjectId, e.Timestamp });
        builder.HasIndex(e => new { e.EntityType, e.EntityId, e.Timestamp });
        builder.HasIndex(e => e.Timestamp);
    }
}
