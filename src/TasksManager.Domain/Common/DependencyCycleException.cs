namespace TasksManager.Domain.Common;

public sealed class DependencyCycleException : DomainException
{
    public Guid SourceTaskId { get; }
    public Guid TargetTaskId { get; }

    public DependencyCycleException(
        string message,
        Guid sourceTaskId = default,
        Guid targetTaskId = default) : base(message)
    {
        SourceTaskId = sourceTaskId;
        TargetTaskId = targetTaskId;
    }

    public DependencyCycleException(
        Guid sourceTaskId,
        Guid targetTaskId,
        string? message = null)
        : base(message ?? $"Adding dependency from task '{sourceTaskId}' to '{targetTaskId}' would introduce a cycle.")
    {
        SourceTaskId = sourceTaskId;
        TargetTaskId = targetTaskId;
    }
}
