using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Domain.Entities;

public class TestCase : BaseEntity, IAuditableEntity
{
    public Guid ProjectId { get; private set; }
    public Guid? TaskId { get; set; }
    public string Name { get; private set; } = string.Empty;
    public string Target { get; private set; } = string.Empty;
    public TestCaseStatus Status { get; set; } = TestCaseStatus.ToWrite;
    public string? Notes { get; set; }
    public DateTime UpdatedAt { get; private set; }

    public Project Project { get; private set; } = null!;
    public TaskItem? Task { get; private set; }

    private TestCase()
    {
    }

    public TestCase(
        Guid projectId,
        string name,
        string target,
        TestCaseStatus status = TestCaseStatus.ToWrite,
        Guid? taskId = null,
        string? notes = null,
        DateTime? utcNow = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainValidationException("ProjectId cannot be empty.");
        }

        ProjectId = projectId;
        Update(name, target, status, taskId, notes, utcNow);
    }

    public void Update(
        string name,
        string target,
        TestCaseStatus status,
        Guid? taskId,
        string? notes,
        DateTime? utcNow = null)
    {
        if (taskId.HasValue && taskId.Value == Guid.Empty)
        {
            throw new DomainValidationException("TaskId cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("TestCase name is required.");
        }

        var trimmedName = name.Trim();
        if (trimmedName.Length > 200)
        {
            throw new DomainValidationException("TestCase name cannot exceed 200 characters.");
        }

        if (string.IsNullOrWhiteSpace(target))
        {
            throw new DomainValidationException("TestCase target is required.");
        }

        var trimmedTarget = target.Trim();
        if (trimmedTarget.Length > 300)
        {
            throw new DomainValidationException("TestCase target cannot exceed 300 characters.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new DomainValidationException($"Invalid TestCaseStatus value '{(int)status}'.");
        }

        string? normalizedNotes = null;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            normalizedNotes = notes.Trim();
            if (normalizedNotes.Length > 2000)
            {
                throw new DomainValidationException("TestCase notes cannot exceed 2000 characters.");
            }
        }

        Name = trimmedName;
        Target = trimmedTarget;
        Status = status;
        TaskId = taskId;
        Notes = normalizedNotes;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }
}
