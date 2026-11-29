using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class ResourceConfiguration : IEntityTypeConfiguration<Resource>
{
    public void Configure(EntityTypeBuilder<Resource> builder)
    {
        builder.ToTable("Resources");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Name).IsRequired().HasMaxLength(120);
        builder.Property(e => e.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.Capacity).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.Unit).IsRequired().HasMaxLength(30);
        builder.Property(e => e.CostPerUnit).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.Notes).HasMaxLength(1000);
    }
}
