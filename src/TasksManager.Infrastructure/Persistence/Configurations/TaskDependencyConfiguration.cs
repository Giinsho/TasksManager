using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class TaskDependencyConfiguration : IEntityTypeConfiguration<TaskDependency>
{
    public void Configure(EntityTypeBuilder<TaskDependency> builder)
    {
        builder.ToTable("TaskDependencies");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.CreatedAt).IsRequired();

        builder.HasIndex(e => new { e.TaskId, e.DependsOnTaskId }).IsUnique();

        builder.HasOne(e => e.Task)
            .WithMany(t => t.Dependencies)
            .HasForeignKey(e => e.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.DependsOnTask)
            .WithMany(t => t.Dependents)
            .HasForeignKey(e => e.DependsOnTaskId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
