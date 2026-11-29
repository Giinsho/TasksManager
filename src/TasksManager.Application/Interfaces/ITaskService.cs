using TasksManager.Application.DTOs;

namespace TasksManager.Application.Interfaces;

public interface ITaskService
{
    Task<ProjectBoardDto?> GetBoardAsync(Guid projectId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskListItemDto>> GetTaskListAsync(Guid projectId, TaskFilterRequest? filter = null, CancellationToken ct = default);
    Task<ProjectTimelineDto?> GetTimelineAsync(Guid projectId, CancellationToken ct = default);
    Task<TaskDetailDto?> GetTaskDetailAsync(Guid taskId, CancellationToken ct = default);

    Task<TaskDetailDto> CreateTaskAsync(Guid projectId, CreateTaskRequest request, CancellationToken ct = default);
    Task<TaskDetailDto> UpdateTaskAsync(Guid taskId, UpdateTaskRequest request, CancellationToken ct = default);
    Task<TaskDetailDto> MoveStageAsync(Guid taskId, MoveTaskStageRequest request, CancellationToken ct = default);
    Task ReorderTasksAsync(Guid projectId, Guid stageId, IReadOnlyList<Guid> orderedTaskIds, CancellationToken ct = default);
    Task DeleteTaskAsync(Guid taskId, CancellationToken ct = default);

    Task<TaskDependencyDto> AddDependencyAsync(Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default);
    Task RemoveDependencyAsync(Guid dependencyId, CancellationToken ct = default);
    Task RemoveDependencyAsync(Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default);

    Task<TimeEntryDto> LogTimeAsync(Guid taskId, LogTimeRequest request, CancellationToken ct = default);
    Task DeleteTimeEntryAsync(Guid timeEntryId, CancellationToken ct = default);

    Task<CommentDto> AddCommentAsync(Guid taskId, AddCommentRequest request, CancellationToken ct = default);
    Task<CommentDto> EditCommentAsync(Guid commentId, string body, CancellationToken ct = default);
    Task DeleteCommentAsync(Guid commentId, CancellationToken ct = default);
}
