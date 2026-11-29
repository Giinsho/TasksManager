using TasksManager.Domain.Common;

namespace TasksManager.Domain.Entities;

public class TaskDependency : BaseEntity, IAuditableEntity
{
    public Guid TaskId { get; private set; }
    public Guid DependsOnTaskId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public TaskItem Task { get; private set; } = null!;
    public TaskItem DependsOnTask { get; private set; } = null!;

    private TaskDependency()
    {
    }

    public TaskDependency(Guid taskId, Guid dependsOnTaskId, DateTime? utcNow = null)
    {
        if (taskId == Guid.Empty)
        {
            throw new DomainValidationException("TaskId cannot be empty.");
        }

        if (dependsOnTaskId == Guid.Empty)
        {
            throw new DomainValidationException("DependsOnTaskId cannot be empty.");
        }

        if (taskId == dependsOnTaskId)
        {
            throw new DependencyCycleException("A task cannot depend on itself.", taskId, dependsOnTaskId);
        }

        TaskId = taskId;
        DependsOnTaskId = dependsOnTaskId;
        CreatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }
}
