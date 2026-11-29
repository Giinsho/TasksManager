using TasksManager.Domain.Common;

namespace TasksManager.Domain.Rules;

public static class WorkflowGraphValidator
{
    public static void ValidateNoDependencyCycle(
        Guid taskId,
        Guid dependsOnTaskId,
        IReadOnlyCollection<(Guid TaskId, Guid DependsOnTaskId)> existingEdges)
    {
        if (taskId == Guid.Empty)
        {
            throw new DomainValidationException("TaskId cannot be empty.");
        }

        if (dependsOnTaskId == Guid.Empty)
        {
            throw new DomainValidationException("DependsOnTaskId cannot be empty.");
        }

        ArgumentNullException.ThrowIfNull(existingEdges);

        if (taskId == dependsOnTaskId)
        {
            throw new DependencyCycleException(
                "A task cannot depend on itself.",
                taskId,
                dependsOnTaskId);
        }

        var adjacency = new Dictionary<Guid, List<Guid>>();
        foreach (var (source, target) in existingEdges)
        {
            if (!adjacency.TryGetValue(source, out var neighbors))
            {
                neighbors = [];
                adjacency[source] = neighbors;
            }

            neighbors.Add(target);
        }

        var queue = new Queue<Guid>();
        var visited = new HashSet<Guid> { dependsOnTaskId };
        queue.Enqueue(dependsOnTaskId);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!adjacency.TryGetValue(current, out var nextNodes))
            {
                continue;
            }

            foreach (var next in nextNodes)
            {
                if (next == taskId)
                {
                    throw new DependencyCycleException(
                        $"Adding dependency from task '{taskId}' to '{dependsOnTaskId}' would create a dependency cycle.",
                        taskId,
                        dependsOnTaskId);
                }

                if (visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }
    }

    public static void ValidateNewDependency(
        Guid taskId,
        Guid taskProjectId,
        Guid dependsOnTaskId,
        Guid dependsOnProjectId,
        IReadOnlyCollection<(Guid TaskId, Guid DependsOnTaskId)> existingEdges)
    {
        if (taskProjectId == Guid.Empty)
        {
            throw new DomainValidationException("Task project ID cannot be empty.");
        }

        if (dependsOnProjectId == Guid.Empty)
        {
            throw new DomainValidationException("Prerequisite task project ID cannot be empty.");
        }

        ArgumentNullException.ThrowIfNull(existingEdges);

        if (taskProjectId != dependsOnProjectId)
        {
            throw new DomainValidationException("Task dependencies must belong to the same project.");
        }

        if (existingEdges.Any(e => e.TaskId == taskId && e.DependsOnTaskId == dependsOnTaskId))
        {
            throw new DomainValidationException("This task dependency already exists.");
        }

        ValidateNoDependencyCycle(taskId, dependsOnTaskId, existingEdges);
    }

    public static void ValidateNoParentCycle(
        Guid taskId,
        Guid? newParentTaskId,
        IReadOnlyDictionary<Guid, Guid?> parentByTaskId)
    {
        if (taskId == Guid.Empty)
        {
            throw new DomainValidationException("TaskId cannot be empty.");
        }

        ArgumentNullException.ThrowIfNull(parentByTaskId);

        if (!newParentTaskId.HasValue)
        {
            return;
        }

        if (newParentTaskId.Value == Guid.Empty)
        {
            throw new DomainValidationException("ParentTaskId cannot be empty.");
        }

        if (newParentTaskId.Value == taskId)
        {
            throw new DependencyCycleException(
                "A task cannot be its own parent.",
                taskId,
                newParentTaskId.Value);
        }

        var current = newParentTaskId;
        var visited = new HashSet<Guid>();

        while (current.HasValue)
        {
            if (current.Value == taskId)
            {
                throw new DependencyCycleException(
                    $"Setting parent task '{newParentTaskId}' on task '{taskId}' would create a parent-child cycle.",
                    taskId,
                    newParentTaskId.Value);
            }

            if (!visited.Add(current.Value))
            {
                break;
            }

            if (!parentByTaskId.TryGetValue(current.Value, out var nextParent))
            {
                break;
            }

            current = nextParent;
        }
    }

    public static void ValidateParentAssignment(
        Guid taskId,
        Guid taskProjectId,
        Guid? newParentTaskId,
        Guid? newParentProjectId,
        IReadOnlyDictionary<Guid, Guid?> parentByTaskId)
    {
        if (taskProjectId == Guid.Empty)
        {
            throw new DomainValidationException("Task project ID cannot be empty.");
        }

        if (newParentTaskId.HasValue && newParentProjectId != taskProjectId)
        {
            throw new DomainValidationException("Parent task must belong to the same project.");
        }

        ValidateNoParentCycle(taskId, newParentTaskId, parentByTaskId);
    }
}
