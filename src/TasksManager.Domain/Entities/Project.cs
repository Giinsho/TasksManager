using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Entities;

public class Project : BaseEntity, IAuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string Key { get; private set; } = string.Empty;
    public string? Description { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.Planning;
    public DateTime? StartDate { get; private set; }
    public DateTime? DueDate { get; private set; }
    public string Color { get; private set; } = "#8b5cf6";
    public Guid WorkflowId { get; set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public Workflow Workflow { get; private set; } = null!;
    public ICollection<TaskItem> Tasks { get; } = new List<TaskItem>();
    public ICollection<Milestone> Milestones { get; } = new List<Milestone>();
    public ICollection<ProjectMember> Members { get; } = new List<ProjectMember>();
    public ICollection<ResourceAllocation> ResourceAllocations { get; } = new List<ResourceAllocation>();
    public ICollection<RepositoryLink> RepositoryLinks { get; } = new List<RepositoryLink>();
    public ICollection<ProjectNote> Notes { get; } = new List<ProjectNote>();
    public ICollection<TestCase> TestCases { get; } = new List<TestCase>();
    public ICollection<IssueEntry> IssueEntries { get; } = new List<IssueEntry>();

    private Project()
    {
    }

    public Project(
        string name,
        string key,
        Guid workflowId,
        string? description = null,
        ProjectStatus status = ProjectStatus.Planning,
        DateTime? startDate = null,
        DateTime? dueDate = null,
        string color = "#8b5cf6",
        DateTime? utcNow = null)
    {
        if (workflowId == Guid.Empty)
        {
            throw new DomainValidationException("WorkflowId cannot be empty.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new DomainValidationException($"Invalid ProjectStatus value '{(int)status}'.");
        }

        DateRangeRules.ValidateDateRange(startDate, dueDate);

        Name = ValidateName(name);
        Key = ProjectKeyRules.Validate(key);
        Description = NormalizeDescription(description);
        Status = status;
        StartDate = UtcDateTime.Normalize(startDate);
        DueDate = UtcDateTime.Normalize(dueDate);
        Color = ColorValidationRules.ValidateHexColor(color, nameof(Color));
        WorkflowId = workflowId;

        var now = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
        CreatedAt = now;
        UpdatedAt = now;
    }

    public void UpdateDetails(
        string name,
        string key,
        string? description,
        ProjectStatus status,
        string color,
        DateTime? utcNow = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new DomainValidationException($"Invalid ProjectStatus value '{(int)status}'.");
        }

        Name = ValidateName(name);
        Key = ProjectKeyRules.Validate(key);
        Description = NormalizeDescription(description);
        Status = status;
        Color = ColorValidationRules.ValidateHexColor(color, nameof(Color));
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void UpdateDates(DateTime? startDate, DateTime? dueDate, DateTime? utcNow = null)
    {
        DateRangeRules.ValidateDateRange(startDate, dueDate);
        StartDate = UtcDateTime.Normalize(startDate);
        DueDate = UtcDateTime.Normalize(dueDate);
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void UpdateStatus(ProjectStatus status, DateTime? utcNow = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new DomainValidationException($"Invalid ProjectStatus value '{(int)status}'.");
        }

        Status = status;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void Archive(DateTime? utcNow = null)
    {
        Status = ProjectStatus.Archived;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void Restore(ProjectStatus status = ProjectStatus.Active, DateTime? utcNow = null)
    {
        if (!Enum.IsDefined(status) || status == ProjectStatus.Archived)
        {
            throw new DomainValidationException("Restore status must be a valid non-archived ProjectStatus.");
        }

        Status = status;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void Touch(DateTime? utcNow = null)
    {
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Project name is required.");
        }

        var trimmed = name.Trim();
        if (trimmed.Length > 150)
        {
            throw new DomainValidationException("Project name cannot exceed 150 characters.");
        }

        return trimmed;
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var trimmed = description.Trim();
        if (trimmed.Length > 4000)
        {
            throw new DomainValidationException("Project description cannot exceed 4000 characters.");
        }

        return trimmed;
    }
}
