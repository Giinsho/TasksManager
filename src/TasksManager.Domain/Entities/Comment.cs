using TasksManager.Domain.Common;

namespace TasksManager.Domain.Entities;

public class Comment : BaseEntity, IAuditableEntity
{
    public Guid TaskId { get; private set; }
    public Guid? AuthorId { get; set; }
    public string Body { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public TaskItem Task { get; private set; } = null!;
    public Person? Author { get; private set; }

    private Comment()
    {
    }

    public Comment(
        Guid taskId,
        string body,
        Guid? authorId = null,
        DateTime? utcNow = null)
    {
        if (taskId == Guid.Empty)
        {
            throw new DomainValidationException("TaskId cannot be empty.");
        }

        if (authorId.HasValue && authorId.Value == Guid.Empty)
        {
            throw new DomainValidationException("AuthorId cannot be empty.");
        }

        TaskId = taskId;
        AuthorId = authorId;
        Body = ValidateBody(body);
        CreatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void Edit(string body, DateTime? utcNow = null)
    {
        Body = ValidateBody(body);
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    private static string ValidateBody(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new DomainValidationException("Comment body is required.");
        }

        var trimmed = body.Trim();
        if (trimmed.Length > 4000)
        {
            throw new DomainValidationException("Comment body cannot exceed 4000 characters.");
        }

        return trimmed;
    }
}
