using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Entities;

public class WorkflowStage : BaseEntity, IAuditableEntity
{
    public Guid WorkflowId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public StageCategory Category { get; set; }
    public string Color { get; private set; } = "#8b5cf6";
    public int Order { get; private set; }
    public int? WipLimit { get; private set; }

    public Workflow Workflow { get; private set; } = null!;
    public ICollection<TaskItem> Tasks { get; } = new List<TaskItem>();
    public ICollection<WorkflowTransition> OutgoingTransitions { get; } = new List<WorkflowTransition>();
    public ICollection<WorkflowTransition> IncomingTransitions { get; } = new List<WorkflowTransition>();

    private WorkflowStage()
    {
    }

    public WorkflowStage(
        Guid workflowId,
        string name,
        StageCategory category,
        int order,
        string color = "#8b5cf6",
        int? wipLimit = null)
    {
        if (workflowId == Guid.Empty)
        {
            throw new DomainValidationException("WorkflowId cannot be empty.");
        }

        WorkflowId = workflowId;
        Update(name, category, order, color, wipLimit);
    }

    public void Update(
        string name,
        StageCategory category,
        int order,
        string color,
        int? wipLimit)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Stage name is required.");
        }

        var trimmedName = name.Trim();
        if (trimmedName.Length > 80)
        {
            throw new DomainValidationException("Stage name cannot exceed 80 characters.");
        }

        if (!Enum.IsDefined(category))
        {
            throw new DomainValidationException($"Invalid StageCategory value '{(int)category}'.");
        }

        if (order < 0)
        {
            throw new DomainValidationException("Stage order must be >= 0.");
        }

        if (wipLimit.HasValue && wipLimit.Value < 1)
        {
            throw new DomainValidationException("Stage WIP limit must be >= 1 when specified.");
        }

        Name = trimmedName;
        Category = category;
        Order = order;
        Color = ColorValidationRules.ValidateHexColor(color, nameof(Color));
        WipLimit = wipLimit;
    }
}
