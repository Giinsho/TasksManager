using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Domain.Entities;

public class IssueEntry : BaseEntity, IAuditableEntity
{
    public Guid ProjectId { get; private set; }
    public Guid? TaskId { get; set; }
    public IssueSeverity Severity { get; set; }
    public string Title { get; private set; } = string.Empty;
    public string? Details { get; set; }
    public string? Source { get; set; }
    public IssueStatus Status { get; private set; } = IssueStatus.Open;
    public DateTime CreatedAt { get; private set; }
    public DateTime? ResolvedAt { get; private set; }

    public Project Project { get; private set; } = null!;
    public TaskItem? Task { get; private set; }

    private IssueEntry()
    {
    }

    public IssueEntry(
        Guid projectId,
        IssueSeverity severity,
        string title,
        string? details = null,
        string? source = null,
        Guid? taskId = null,
        IssueStatus status = IssueStatus.Open,
        DateTime? utcNow = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainValidationException("ProjectId cannot be empty.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new DomainValidationException($"Invalid IssueStatus value '{(int)status}'.");
        }

        var now = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);

        ProjectId = projectId;
        UpdateDetails(severity, title, details, source, taskId);
        Status = status;
        CreatedAt = now;
        ResolvedAt = status == IssueStatus.Resolved ? now : null;
    }

    public void Resolve(DateTime? utcNow = null)
    {
        var now = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
        Status = IssueStatus.Resolved;
        ResolvedAt ??= now;
    }

    public void Reopen()
    {
        Status = IssueStatus.Open;
        ResolvedAt = null;
    }

    public void ChangeStatus(IssueStatus newStatus, DateTime? utcNow = null)
    {
        if (!Enum.IsDefined(newStatus))
        {
            throw new DomainValidationException($"Invalid IssueStatus value '{(int)newStatus}'.");
        }

        if (newStatus == IssueStatus.Resolved)
        {
            Resolve(utcNow);
            return;
        }

        Status = newStatus;
        ResolvedAt = null;
    }

    public void UpdateDetails(
        IssueSeverity severity,
        string title,
        string? details,
        string? source,
        Guid? taskId)
    {
        if (taskId.HasValue && taskId.Value == Guid.Empty)
        {
            throw new DomainValidationException("TaskId cannot be empty.");
        }

        if (!Enum.IsDefined(severity))
        {
            throw new DomainValidationException($"Invalid IssueSeverity value '{(int)severity}'.");
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainValidationException("Issue title is required.");
        }

        var trimmedTitle = title.Trim();
        if (trimmedTitle.Length > 200)
        {
            throw new DomainValidationException("Issue title cannot exceed 200 characters.");
        }

        string? normalizedDetails = null;
        if (!string.IsNullOrWhiteSpace(details))
        {
            normalizedDetails = details.Trim();
            if (normalizedDetails.Length > 4000)
            {
                throw new DomainValidationException("Issue details cannot exceed 4000 characters.");
            }
        }

        string? normalizedSource = null;
        if (!string.IsNullOrWhiteSpace(source))
        {
            normalizedSource = source.Trim();
            if (normalizedSource.Length > 120)
            {
                throw new DomainValidationException("Issue source cannot exceed 120 characters.");
            }
        }

        Severity = severity;
        Title = trimmedTitle;
        Details = normalizedDetails;
        Source = normalizedSource;
        TaskId = taskId;
    }
}
