using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class IssueEntryConfiguration : IEntityTypeConfiguration<IssueEntry>
{
    public void Configure(EntityTypeBuilder<IssueEntry> builder)
    {
        builder.ToTable("IssueEntries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Severity).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Details).HasMaxLength(4000);
        builder.Property(e => e.Source).HasMaxLength(120);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();

        builder.HasIndex(e => e.ProjectId);
        builder.HasIndex(e => e.TaskId);
        builder.HasIndex(e => new { e.Status, e.Severity });

        builder.HasOne(e => e.Project)
            .WithMany(p => p.IssueEntries)
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Task)
            .WithMany(t => t.IssueEntries)
            .HasForeignKey(e => e.TaskId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
