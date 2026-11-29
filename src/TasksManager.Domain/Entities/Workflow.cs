using TasksManager.Domain.Common;

namespace TasksManager.Domain.Entities;

public class Workflow : BaseEntity, IAuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsTemplate { get; set; } = true;
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public ICollection<WorkflowStage> Stages { get; } = new List<WorkflowStage>();
    public ICollection<WorkflowTransition> Transitions { get; } = new List<WorkflowTransition>();
    public ICollection<Project> Projects { get; } = new List<Project>();

    private Workflow()
    {
    }

    public Workflow(
        string name,
        string? description = null,
        bool isTemplate = true,
        DateTime? utcNow = null)
    {
        Name = ValidateName(name);
        Description = NormalizeOptional(description, 1000, nameof(Description));
        IsTemplate = isTemplate;

        var now = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
        CreatedAt = now;
        UpdatedAt = now;
    }

    public void UpdateDetails(
        string name,
        string? description,
        bool isTemplate,
        DateTime? utcNow = null)
    {
        Name = ValidateName(name);
        Description = NormalizeOptional(description, 1000, nameof(Description));
        IsTemplate = isTemplate;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void Touch(DateTime? utcNow = null)
    {
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public WorkflowTransition AddTransition(WorkflowStage fromStage, WorkflowStage toStage, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(fromStage);
        ArgumentNullException.ThrowIfNull(toStage);

        if (fromStage.WorkflowId != Id)
        {
            throw new DomainValidationException("Source stage does not belong to this workflow.");
        }

        if (toStage.WorkflowId != Id)
        {
            throw new DomainValidationException("Target stage does not belong to this workflow.");
        }

        var transition = new WorkflowTransition(Id, fromStage.Id, toStage.Id, name);
        Transitions.Add(transition);
        return transition;
    }

    public Workflow Clone(string? newName = null, DateTime? utcNow = null)
    {
        var now = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
        var clonedName = string.IsNullOrWhiteSpace(newName)
            ? $"{Name} (Copy)"
            : newName.Trim();

        if (clonedName.Length > 120)
        {
            clonedName = clonedName[..120];
        }

        var clone = new Workflow(clonedName, Description, isTemplate: true, utcNow: now);
        var stageIdMap = new Dictionary<Guid, Guid>();

        foreach (var stage in Stages.OrderBy(s => s.Order))
        {
            var clonedStage = new WorkflowStage(
                clone.Id,
                stage.Name,
                stage.Category,
                stage.Order,
                stage.Color,
                stage.WipLimit);

            stageIdMap[stage.Id] = clonedStage.Id;
            clone.Stages.Add(clonedStage);
        }

        foreach (var transition in Transitions)
        {
            if (stageIdMap.TryGetValue(transition.FromStageId, out var newFromId)
                && stageIdMap.TryGetValue(transition.ToStageId, out var newToId))
            {
                var clonedTransition = new WorkflowTransition(
                    clone.Id,
                    newFromId,
                    newToId,
                    transition.Name);

                clone.Transitions.Add(clonedTransition);
            }
        }

        return clone;
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Workflow name is required.");
        }

        var trimmed = name.Trim();
        if (trimmed.Length > 120)
        {
            throw new DomainValidationException("Workflow name cannot exceed 120 characters.");
        }

        return trimmed;
    }

    private static string? NormalizeOptional(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainValidationException($"{fieldName} cannot exceed {maxLength} characters.");
        }

        return trimmed;
    }
}
