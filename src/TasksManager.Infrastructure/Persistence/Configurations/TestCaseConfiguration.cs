using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class TestCaseConfiguration : IEntityTypeConfiguration<TestCase>
{
    public void Configure(EntityTypeBuilder<TestCase> builder)
    {
        builder.ToTable("TestCases");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Target).IsRequired().HasMaxLength(300);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.Notes).HasMaxLength(2000);
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.HasIndex(e => e.ProjectId);
        builder.HasIndex(e => e.TaskId);

        builder.HasOne(e => e.Project)
            .WithMany(p => p.TestCases)
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Task)
            .WithMany(t => t.TestCases)
            .HasForeignKey(e => e.TaskId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
