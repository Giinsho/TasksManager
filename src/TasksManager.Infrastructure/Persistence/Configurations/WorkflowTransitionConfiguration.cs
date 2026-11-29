using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class WorkflowTransitionConfiguration : IEntityTypeConfiguration<WorkflowTransition>
{
    public void Configure(EntityTypeBuilder<WorkflowTransition> builder)
    {
        builder.ToTable("WorkflowTransitions");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Name).HasMaxLength(80);

        builder.HasIndex(e => new { e.WorkflowId, e.FromStageId, e.ToStageId }).IsUnique();

        builder.HasOne(e => e.Workflow)
            .WithMany(w => w.Transitions)
            .HasForeignKey(e => e.WorkflowId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.FromStage)
            .WithMany(s => s.OutgoingTransitions)
            .HasForeignKey(e => new { e.WorkflowId, e.FromStageId })
            .HasPrincipalKey(s => new { s.WorkflowId, s.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.ToStage)
            .WithMany(s => s.IncomingTransitions)
            .HasForeignKey(e => new { e.WorkflowId, e.ToStageId })
            .HasPrincipalKey(s => new { s.WorkflowId, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
