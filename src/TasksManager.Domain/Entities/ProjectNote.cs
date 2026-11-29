using TasksManager.Domain.Common;

namespace TasksManager.Domain.Entities;

public class ProjectNote : BaseEntity, IAuditableEntity
{
    public Guid ProjectId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public Project Project { get; private set; } = null!;

    private ProjectNote()
    {
    }

    public ProjectNote(
        Guid projectId,
        string title,
        string body = "",
        DateTime? utcNow = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainValidationException("ProjectId cannot be empty.");
        }

        var now = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
        ProjectId = projectId;
        CreatedAt = now;
        Update(title, body, now);
    }

    public void Update(string title, string body, DateTime? utcNow = null)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainValidationException("Note title is required.");
        }

        var trimmedTitle = title.Trim();
        if (trimmedTitle.Length > 200)
        {
            throw new DomainValidationException("Note title cannot exceed 200 characters.");
        }

        Title = trimmedTitle;
        Body = body ?? string.Empty;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }
}
