using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TasksManager.Domain.Entities;

namespace TasksManager.Infrastructure.Persistence.Configurations;

public sealed class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("Comments");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Body).IsRequired().HasMaxLength(4000);
        builder.Property(e => e.CreatedAt).IsRequired();

        builder.HasIndex(e => e.TaskId);

        builder.HasOne(e => e.Task)
            .WithMany(t => t.Comments)
            .HasForeignKey(e => e.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Author)
            .WithMany(p => p.Comments)
            .HasForeignKey(e => e.AuthorId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
