using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class RepositoryLinkConfiguration : IEntityTypeConfiguration<RepositoryLink>
{
    public void Configure(EntityTypeBuilder<RepositoryLink> builder)
    {
        builder.ToTable("RepositoryLinks");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Url).IsRequired().HasMaxLength(500);
        builder.Property(e => e.Provider).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.DefaultBranch).IsRequired().HasMaxLength(100);
        builder.Property(e => e.Notes).HasMaxLength(2000);

        builder.HasIndex(e => e.ProjectId);

        builder.HasOne(e => e.Project)
            .WithMany(p => p.RepositoryLinks)
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
