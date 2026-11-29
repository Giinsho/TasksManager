using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable("TaskItems");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Ignore(e => e.Duration);
        builder.Ignore(e => e.IsOverdue);
        builder.Ignore(e => e.LoggedHours);

        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(8000);
        builder.Property(e => e.StageId).IsRequired();
        builder.Property(e => e.Priority).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.EstimateHours).HasPrecision(8, 2);
        builder.Property(e => e.Tags).HasMaxLength(500);
        builder.Property(e => e.Order).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.HasIndex(e => new { e.ProjectId, e.StageId, e.Order });
        builder.HasIndex(e => e.AssigneeId);
        builder.HasIndex(e => e.MilestoneId);
        builder.HasIndex(e => e.ParentTaskId);

        builder.HasOne(e => e.Project)
            .WithMany(p => p.Tasks)
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Stage)
            .WithMany(s => s.Tasks)
            .HasForeignKey(e => e.StageId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Assignee)
            .WithMany(p => p.AssignedTasks)
            .HasForeignKey(e => e.AssigneeId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.ParentTask)
            .WithMany(p => p.Subtasks)
            .HasForeignKey(e => e.ParentTaskId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.Milestone)
            .WithMany(m => m.Tasks)
            .HasForeignKey(e => e.MilestoneId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
