using TasksManager.Application.Common;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Rules;

namespace TasksManager.Application.Services;

public sealed class TaskService : ITaskService
{
    private readonly IAppSessionFactory _sessionFactory;
    private readonly IAppReadStore _readStore;
    private readonly TimeProvider _timeProvider;

    public TaskService(
        IAppSessionFactory sessionFactory,
        IAppReadStore readStore,
        TimeProvider timeProvider)
    {
        _sessionFactory = sessionFactory;
        _readStore = readStore;
        _timeProvider = timeProvider;
    }

    public Task<ProjectBoardDto?> GetBoardAsync(Guid projectId, CancellationToken ct = default)
        => _readStore.GetBoardAsync(projectId, _timeProvider.GetUtcNow().UtcDateTime, ct);

    public Task<IReadOnlyList<TaskListItemDto>> GetTaskListAsync(Guid projectId, TaskFilterRequest? filter = null, CancellationToken ct = default)
        => _readStore.GetTaskListAsync(projectId, filter ?? new TaskFilterRequest(), _timeProvider.GetUtcNow().UtcDateTime, ct);

    public Task<ProjectTimelineDto?> GetTimelineAsync(Guid projectId, CancellationToken ct = default)
        => _readStore.GetTimelineAsync(projectId, _timeProvider.GetUtcNow().UtcDateTime, ct);

    public Task<TaskDetailDto?> GetTaskDetailAsync(Guid taskId, CancellationToken ct = default)
        => _readStore.GetTaskDetailAsync(taskId, _timeProvider.GetUtcNow().UtcDateTime, ct);

    public async Task<TaskDetailDto> CreateTaskAsync(Guid projectId, CreateTaskRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var project = await session.GetProjectForUpdateAsync(projectId, ct)
            ?? throw new NotFoundException(nameof(Project), projectId);

        var stages = await session.GetWorkflowStagesAsync(project.WorkflowId, ct);
        if (stages.Count == 0)
        {
            throw new DomainValidationException("Project workflow has no stages configured.");
        }

        WorkflowStage initialStage;
        if (request.StageId.HasValue)
        {
            initialStage = stages.FirstOrDefault(s => s.Id == request.StageId.Value)
                ?? throw new DomainValidationException("Initial stage does not belong to the project's workflow.");
        }
        else
        {
            initialStage = stages.OrderBy(s => s.Order).First();
        }

        if (request.AssigneeId.HasValue)
        {
            if (request.AssigneeId.Value == Guid.Empty)
            {
                throw new DomainValidationException("AssigneeId cannot be empty.");
            }

            if (!await session.PersonExistsAsync(request.AssigneeId.Value, ct))
            {
                throw new NotFoundException(nameof(Person), request.AssigneeId.Value);
            }
        }

        if (request.MilestoneId.HasValue)
        {
            if (request.MilestoneId.Value == Guid.Empty)
            {
                throw new DomainValidationException("MilestoneId cannot be empty.");
            }

            if (!await session.MilestoneBelongsToProjectAsync(request.MilestoneId.Value, projectId, ct))
            {
                throw new DomainValidationException("Milestone does not belong to this project.");
            }
        }

        if (request.ParentTaskId.HasValue)
        {
            if (request.ParentTaskId.Value == Guid.Empty)
            {
                throw new DomainValidationException("ParentTaskId cannot be empty.");
            }

            if (!await session.TaskBelongsToProjectAsync(request.ParentTaskId.Value, projectId, ct))
            {
                throw new DomainValidationException("Parent task must belong to the same project.");
            }
        }

        var targetStageCount = await session.CountTasksInStageAsync(projectId, initialStage.Id, null, ct);
        var order = request.Order ?? (targetStageCount == 0
            ? 0
            : await session.GetMaxTaskOrderInStageAsync(projectId, initialStage.Id, ct) + 1);

        var task = new TaskItem(
            projectId,
            request.Title,
            initialStage,
            targetStageCount,
            request.Priority,
            request.Description,
            request.AssigneeId,
            request.EstimateHours,
            request.StartDate,
            request.DueDate,
            request.ParentTaskId,
            request.MilestoneId,
            request.Tags,
            order,
            utcNow);

        session.Add(task);
        await session.SaveChangesAsync(ct);

        return await _readStore.GetTaskDetailAsync(task.Id, utcNow, ct)
            ?? throw new NotFoundException(nameof(TaskItem), task.Id);
    }

    public async Task<TaskDetailDto> UpdateTaskAsync(Guid taskId, UpdateTaskRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var task = await session.GetTaskForUpdateAsync(taskId, ct)
            ?? throw new NotFoundException(nameof(TaskItem), taskId);

        if (request.AssigneeId.HasValue)
        {
            if (request.AssigneeId.Value == Guid.Empty)
            {
                throw new DomainValidationException("AssigneeId cannot be empty.");
            }

            if (!await session.PersonExistsAsync(request.AssigneeId.Value, ct))
            {
                throw new NotFoundException(nameof(Person), request.AssigneeId.Value);
            }
        }

        if (request.MilestoneId.HasValue)
        {
            if (request.MilestoneId.Value == Guid.Empty)
            {
                throw new DomainValidationException("MilestoneId cannot be empty.");
            }

            if (!await session.MilestoneBelongsToProjectAsync(request.MilestoneId.Value, task.ProjectId, ct))
            {
                throw new DomainValidationException("Milestone does not belong to this project.");
            }
        }

        if (request.ParentTaskId != task.ParentTaskId)
        {
            if (request.ParentTaskId.HasValue)
            {
                if (request.ParentTaskId.Value == Guid.Empty)
                {
                    throw new DomainValidationException("ParentTaskId cannot be empty.");
                }

                var parentTask = await session.GetTaskForUpdateAsync(request.ParentTaskId.Value, ct);
                if (parentTask is null || parentTask.ProjectId != task.ProjectId)
                {
                    var otherProjectId = parentTask?.ProjectId;
                    var emptyMap = new Dictionary<Guid, Guid?>();
                    WorkflowGraphValidator.ValidateParentAssignment(
                        task.Id,
                        task.ProjectId,
                        request.ParentTaskId,
                        otherProjectId,
                        emptyMap);
                }
            }

            var parentMap = await session.GetProjectParentMapAsync(task.ProjectId, ct);
            task.UpdateParentTask(request.ParentTaskId, parentMap, utcNow);
        }

        task.UpdateDetails(
            request.Title,
            request.Description,
            request.Priority,
            request.AssigneeId,
            request.EstimateHours,
            request.StartDate,
            request.DueDate,
            request.MilestoneId,
            request.Tags,
            utcNow);

        if (request.StageId != task.StageId)
        {
            var project = await session.GetProjectForUpdateAsync(task.ProjectId, ct)
                ?? throw new NotFoundException(nameof(Project), task.ProjectId);

            var currentStage = await session.GetWorkflowStageForUpdateAsync(task.StageId, ct)
                ?? throw new NotFoundException(nameof(WorkflowStage), task.StageId);

            var targetStage = await session.GetWorkflowStageForUpdateAsync(request.StageId, ct)
                ?? throw new NotFoundException(nameof(WorkflowStage), request.StageId);

            if (targetStage.WorkflowId != project.WorkflowId)
            {
                throw new WorkflowTransitionException(
                    "Target stage does not belong to the project's workflow.",
                    project.WorkflowId,
                    task.StageId,
                    request.StageId);
            }

            var transitions = await session.GetWorkflowTransitionsAsync(project.WorkflowId, ct);
            var targetStageCount = await session.CountTasksInStageAsync(task.ProjectId, targetStage.Id, task.Id, ct);
            task.MoveToStage(currentStage, targetStage, targetStageCount, transitions, utcNow);
        }

        await session.SaveChangesAsync(ct);

        return await _readStore.GetTaskDetailAsync(task.Id, utcNow, ct)
            ?? throw new NotFoundException(nameof(TaskItem), task.Id);
    }

    public async Task<TaskDetailDto> MoveStageAsync(Guid taskId, MoveTaskStageRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var task = await session.GetTaskForUpdateAsync(taskId, ct)
            ?? throw new NotFoundException(nameof(TaskItem), taskId);

        var project = await session.GetProjectForUpdateAsync(task.ProjectId, ct)
            ?? throw new NotFoundException(nameof(Project), task.ProjectId);

        var currentStage = await session.GetWorkflowStageForUpdateAsync(task.StageId, ct)
            ?? throw new NotFoundException(nameof(WorkflowStage), task.StageId);

        var targetStage = await session.GetWorkflowStageForUpdateAsync(request.TargetStageId, ct)
            ?? throw new NotFoundException(nameof(WorkflowStage), request.TargetStageId);

        if (targetStage.WorkflowId != project.WorkflowId)
        {
            throw new WorkflowTransitionException(
                "Target stage does not belong to the project's workflow.",
                project.WorkflowId,
                task.StageId,
                request.TargetStageId);
        }

        var transitions = await session.GetWorkflowTransitionsAsync(project.WorkflowId, ct);
        var targetStageCount = await session.CountTasksInStageAsync(task.ProjectId, targetStage.Id, task.Id, ct);

        task.MoveToStage(currentStage, targetStage, targetStageCount, transitions, utcNow);

        if (request.NewOrder.HasValue)
        {
            task.UpdateOrder(request.NewOrder.Value, utcNow);
        }

        await session.SaveChangesAsync(ct);

        return await _readStore.GetTaskDetailAsync(task.Id, utcNow, ct)
            ?? throw new NotFoundException(nameof(TaskItem), task.Id);
    }

    public async Task ReorderTasksAsync(Guid projectId, Guid stageId, IReadOnlyList<Guid> orderedTaskIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(orderedTaskIds);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        if (!await session.ProjectExistsAsync(projectId, ct))
        {
            throw new NotFoundException(nameof(Project), projectId);
        }

        var tasks = await session.GetTasksByIdsForUpdateAsync(projectId, orderedTaskIds, ct);
        var taskById = tasks.Where(t => t.StageId == stageId).ToDictionary(t => t.Id);

        for (var i = 0; i < orderedTaskIds.Count; i++)
        {
            if (taskById.TryGetValue(orderedTaskIds[i], out var task))
            {
                task.UpdateOrder(i, utcNow);
            }
        }

        await session.SaveChangesAsync(ct);
    }

    public async Task DeleteTaskAsync(Guid taskId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var task = await session.GetTaskForUpdateAsync(taskId, ct)
            ?? throw new NotFoundException(nameof(TaskItem), taskId);

        await session.RemoveTaskDependenciesForTaskAsync(taskId, ct);
        await session.ClearSubtaskParentsAsync(taskId, ct);
        session.Remove(task);
        await session.SaveChangesAsync(ct);
    }

    public async Task<TaskDependencyDto> AddDependencyAsync(Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default)
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var task = await session.GetTaskForUpdateAsync(taskId, ct)
            ?? throw new NotFoundException(nameof(TaskItem), taskId);

        var blocker = await session.GetTaskForUpdateAsync(dependsOnTaskId, ct)
            ?? throw new NotFoundException(nameof(TaskItem), dependsOnTaskId);

        var existingEdges = await session.GetProjectDependencyEdgesAsync(task.ProjectId, ct);

        WorkflowGraphValidator.ValidateNewDependency(
            task.Id,
            task.ProjectId,
            blocker.Id,
            blocker.ProjectId,
            existingEdges);

        var dependency = new TaskDependency(task.Id, blocker.Id, utcNow);
        session.Add(dependency);
        await session.SaveChangesAsync(ct);

        var blockerStage = await session.GetWorkflowStageForUpdateAsync(blocker.StageId, ct)
            ?? throw new NotFoundException(nameof(WorkflowStage), blocker.StageId);

        return new TaskDependencyDto(
            dependency.Id,
            dependency.TaskId,
            dependency.DependsOnTaskId,
            blocker.Title,
            blockerStage.Name,
            blockerStage.Category,
            blockerStage.Color);
    }

    public async Task RemoveDependencyAsync(Guid dependencyId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var dependency = await session.GetTaskDependencyAsync(dependencyId, ct)
            ?? throw new NotFoundException(nameof(TaskDependency), dependencyId);

        session.Remove(dependency);
        await session.SaveChangesAsync(ct);
    }

    public async Task RemoveDependencyAsync(Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var dependency = await session.GetTaskDependencyByPairAsync(taskId, dependsOnTaskId, ct)
            ?? throw new NotFoundException(nameof(TaskDependency), $"{taskId}->{dependsOnTaskId}");

        session.Remove(dependency);
        await session.SaveChangesAsync(ct);
    }

    public async Task<TimeEntryDto> LogTimeAsync(Guid taskId, LogTimeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var task = await session.GetTaskForUpdateAsync(taskId, ct)
            ?? throw new NotFoundException(nameof(TaskItem), taskId);

        Person? person = null;
        if (request.PersonId.HasValue)
        {
            if (request.PersonId.Value == Guid.Empty)
            {
                throw new DomainValidationException("PersonId cannot be empty.");
            }

            person = await session.GetPersonForUpdateAsync(request.PersonId.Value, ct)
                ?? throw new NotFoundException(nameof(Person), request.PersonId.Value);
        }

        var entry = new TimeEntry(
            taskId,
            request.Hours,
            request.LoggedDate,
            request.PersonId,
            request.Description,
            utcNow);

        session.Add(entry);
        await session.SaveChangesAsync(ct);

        return new TimeEntryDto(
            entry.Id,
            entry.TaskId,
            entry.PersonId,
            person?.FullName,
            person?.AvatarColor,
            entry.Hours,
            entry.LoggedDate,
            entry.Description,
            entry.CreatedAt);
    }

    public async Task DeleteTimeEntryAsync(Guid timeEntryId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var entry = await session.GetTimeEntryForUpdateAsync(timeEntryId, ct)
            ?? throw new NotFoundException(nameof(TimeEntry), timeEntryId);

        session.Remove(entry);
        await session.SaveChangesAsync(ct);
    }

    public async Task<CommentDto> AddCommentAsync(Guid taskId, AddCommentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var task = await session.GetTaskForUpdateAsync(taskId, ct)
            ?? throw new NotFoundException(nameof(TaskItem), taskId);

        Person? author = null;
        if (request.AuthorId.HasValue)
        {
            if (request.AuthorId.Value == Guid.Empty)
            {
                throw new DomainValidationException("AuthorId cannot be empty.");
            }

            author = await session.GetPersonForUpdateAsync(request.AuthorId.Value, ct)
                ?? throw new NotFoundException(nameof(Person), request.AuthorId.Value);
        }

        var comment = new Comment(task.Id, request.Body, request.AuthorId, utcNow);
        session.Add(comment);
        await session.SaveChangesAsync(ct);

        return new CommentDto(
            comment.Id,
            comment.TaskId,
            comment.AuthorId,
            author?.FullName,
            author?.AvatarColor,
            comment.Body,
            comment.CreatedAt,
            comment.UpdatedAt);
    }

    public async Task<CommentDto> EditCommentAsync(Guid commentId, string body, CancellationToken ct = default)
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var comment = await session.GetCommentForUpdateAsync(commentId, ct)
            ?? throw new NotFoundException(nameof(Comment), commentId);

        comment.Edit(body, utcNow);
        await session.SaveChangesAsync(ct);

        Person? author = comment.AuthorId.HasValue
            ? await session.GetPersonForUpdateAsync(comment.AuthorId.Value, ct)
            : null;

        return new CommentDto(
            comment.Id,
            comment.TaskId,
            comment.AuthorId,
            author?.FullName,
            author?.AvatarColor,
            comment.Body,
            comment.CreatedAt,
            comment.UpdatedAt);
    }

    public async Task DeleteCommentAsync(Guid commentId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var comment = await session.GetCommentForUpdateAsync(commentId, ct)
            ?? throw new NotFoundException(nameof(Comment), commentId);

        session.Remove(comment);
        await session.SaveChangesAsync(ct);
    }
}
