using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.ToTable("People");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.FullName).IsRequired().HasMaxLength(120);
        builder.Property(e => e.Email).HasMaxLength(200);
        builder.Property(e => e.Title).HasMaxLength(100);
        builder.Property(e => e.AvatarColor).IsRequired().HasMaxLength(7);
        builder.Property(e => e.CapacityHoursPerWeek).HasPrecision(8, 2).IsRequired();
        builder.Property(e => e.IsActive).IsRequired();
        builder.Property(e => e.IdentityUserId).HasMaxLength(450);
        builder.Property(e => e.CreatedAt).IsRequired();

        builder.HasIndex(e => e.Email)
            .IsUnique()
            .HasFilter("[Email] IS NOT NULL");
    }
}
