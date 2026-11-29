namespace TasksManager.Domain.Common;

public sealed class WorkflowTransitionException : DomainException
{
    public Guid? WorkflowId { get; }
    public Guid? FromStageId { get; }
    public Guid? ToStageId { get; }

    public WorkflowTransitionException(
        string message,
        Guid? workflowId = null,
        Guid? fromStageId = null,
        Guid? toStageId = null) : base(message)
    {
        WorkflowId = workflowId;
        FromStageId = fromStageId;
        ToStageId = toStageId;
    }

    public WorkflowTransitionException(
        Guid workflowId,
        Guid fromStageId,
        Guid toStageId,
        string? message = null)
        : base(message ?? $"Transition from stage '{fromStageId}' to stage '{toStageId}' is not allowed in workflow '{workflowId}'.")
    {
        WorkflowId = workflowId;
        FromStageId = fromStageId;
        ToStageId = toStageId;
    }
}
