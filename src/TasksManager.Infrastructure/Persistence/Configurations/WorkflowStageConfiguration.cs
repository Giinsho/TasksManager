using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class WorkflowStageConfiguration : IEntityTypeConfiguration<WorkflowStage>
{
    public void Configure(EntityTypeBuilder<WorkflowStage> builder)
    {
        builder.ToTable("WorkflowStages");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.HasAlternateKey(e => new { e.WorkflowId, e.Id });

        builder.Property(e => e.Name).IsRequired().HasMaxLength(80);
        builder.Property(e => e.Category).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.Color).IsRequired().HasMaxLength(7);
        builder.Property(e => e.Order).IsRequired();

        builder.HasIndex(e => new { e.WorkflowId, e.Name }).IsUnique();
        builder.HasIndex(e => new { e.WorkflowId, e.Order });

        builder.HasOne(e => e.Workflow)
            .WithMany(w => w.Stages)
            .HasForeignKey(e => e.WorkflowId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
