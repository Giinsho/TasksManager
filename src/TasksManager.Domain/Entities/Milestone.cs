using TasksManager.Domain.Common;

namespace TasksManager.Domain.Entities;

public class Milestone : BaseEntity, IAuditableEntity
{
    public Guid ProjectId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime? DueDate { get; private set; }
    public bool IsCompleted { get; set; }
    public DateTime CreatedAt { get; private set; }

    public Project Project { get; private set; } = null!;
    public ICollection<TaskItem> Tasks { get; } = new List<TaskItem>();

    private Milestone()
    {
    }

    public Milestone(
        Guid projectId,
        string name,
        string? description = null,
        DateTime? dueDate = null,
        bool isCompleted = false,
        DateTime? utcNow = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainValidationException("ProjectId cannot be empty.");
        }

        ProjectId = projectId;
        Update(name, description, dueDate, isCompleted);
        CreatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void Update(string name, string? description, DateTime? dueDate, bool isCompleted)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Milestone name is required.");
        }

        var trimmedName = name.Trim();
        if (trimmedName.Length > 120)
        {
            throw new DomainValidationException("Milestone name cannot exceed 120 characters.");
        }

        string? normalizedDescription = null;
        if (!string.IsNullOrWhiteSpace(description))
        {
            normalizedDescription = description.Trim();
            if (normalizedDescription.Length > 1000)
            {
                throw new DomainValidationException("Milestone description cannot exceed 1000 characters.");
            }
        }

        Name = trimmedName;
        Description = normalizedDescription;
        DueDate = UtcDateTime.Normalize(dueDate);
        IsCompleted = isCompleted;
    }
}
