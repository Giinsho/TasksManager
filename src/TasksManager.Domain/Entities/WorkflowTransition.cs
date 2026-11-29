using TasksManager.Domain.Common;

namespace TasksManager.Domain.Entities;

public class WorkflowTransition : BaseEntity, IAuditableEntity
{
    public Guid WorkflowId { get; private set; }
    public Guid FromStageId { get; private set; }
    public Guid ToStageId { get; private set; }
    public string? Name { get; set; }

    public Workflow Workflow { get; private set; } = null!;
    public WorkflowStage FromStage { get; private set; } = null!;
    public WorkflowStage ToStage { get; private set; } = null!;

    private WorkflowTransition()
    {
    }

    public WorkflowTransition(
        Guid workflowId,
        Guid fromStageId,
        Guid toStageId,
        string? name = null)
    {
        if (workflowId == Guid.Empty)
        {
            throw new DomainValidationException("WorkflowId cannot be empty.");
        }

        if (fromStageId == Guid.Empty)
        {
            throw new DomainValidationException("FromStageId cannot be empty.");
        }

        if (toStageId == Guid.Empty)
        {
            throw new DomainValidationException("ToStageId cannot be empty.");
        }

        if (fromStageId == toStageId)
        {
            throw new DomainValidationException("Workflow transition cannot connect a stage to itself.");
        }

        string? normalizedName = null;
        if (!string.IsNullOrWhiteSpace(name))
        {
            normalizedName = name.Trim();
            if (normalizedName.Length > 80)
            {
                throw new DomainValidationException("Transition name cannot exceed 80 characters.");
            }
        }

        WorkflowId = workflowId;
        FromStageId = fromStageId;
        ToStageId = toStageId;
        Name = normalizedName;
    }
}
