using TasksManager.Domain.Enums;

namespace TasksManager.Application.DTOs;

public sealed record StageOptionDto(
    Guid Id,
    string Name,
    StageCategory Category,
    string Color,
    int Order,
    int? WipLimit,
    string? TransitionName);

public sealed record TaskCardDto(
    Guid Id,
    Guid ProjectId,
    string Title,
    Guid StageId,
    string StageName,
    StageCategory StageCategory,
    string StageColor,
    TaskPriority Priority,
    Guid? AssigneeId,
    string? AssigneeName,
    string? AssigneeColor,
    decimal? EstimateHours,
    decimal LoggedHours,
    DateTime? StartDate,
    DateTime? DueDate,
    DateTime? CompletedAt,
    TimeSpan? Duration,
    bool IsOverdue,
    Guid? ParentTaskId,
    Guid? MilestoneId,
    string? MilestoneName,
    string? Tags,
    int Order,
    int SubtaskCount,
    int CompletedSubtaskCount,
    int BlockerCount,
    int CommentCount);

public sealed record BoardColumnDto(
    Guid StageId,
    string Name,
    StageCategory Category,
    string Color,
    int Order,
    int? WipLimit,
    int TaskCount,
    bool IsAtWipLimit,
    bool IsOverWipLimit,
    IReadOnlyList<TaskCardDto> Tasks);

public sealed record AllowedTransitionDto(
    Guid FromStageId,
    Guid ToStageId,
    string? Name);

public sealed record ProjectBoardDto(
    Guid ProjectId,
    string ProjectName,
    Guid WorkflowId,
    string WorkflowName,
    IReadOnlyList<BoardColumnDto> Columns,
    IReadOnlyList<AllowedTransitionDto> AllowedTransitions);

public sealed record TaskListItemDto(
    Guid Id,
    Guid ProjectId,
    string Title,
    Guid StageId,
    string StageName,
    StageCategory StageCategory,
    string StageColor,
    TaskPriority Priority,
    Guid? AssigneeId,
    string? AssigneeName,
    string? AssigneeColor,
    decimal? EstimateHours,
    decimal LoggedHours,
    DateTime? StartDate,
    DateTime? DueDate,
    DateTime? CompletedAt,
    TimeSpan? Duration,
    bool IsOverdue,
    Guid? ParentTaskId,
    string? ParentTaskTitle,
    Guid? MilestoneId,
    string? MilestoneName,
    string? Tags,
    int Order,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record TaskFilterRequest(
    string? Search = null,
    Guid? StageId = null,
    TaskPriority? Priority = null,
    Guid? AssigneeId = null,
    Guid? MilestoneId = null,
    bool OverdueOnly = false,
    string? Tag = null,
    string SortBy = "Order",
    bool SortDescending = false);

public sealed record TimelineTaskDto(
    Guid Id,
    string Title,
    Guid StageId,
    string StageName,
    StageCategory StageCategory,
    string StageColor,
    TaskPriority Priority,
    string? AssigneeName,
    string? AssigneeColor,
    DateTime StartDate,
    DateTime DueDate,
    TimeSpan Duration,
    bool IsOverdue,
    Guid? MilestoneId);

public sealed record ProjectTimelineDto(
    Guid ProjectId,
    DateTime? TimelineStart,
    DateTime? TimelineEnd,
    IReadOnlyList<TimelineTaskDto> ScheduledTasks,
    IReadOnlyList<TaskListItemDto> UnscheduledTasks,
    IReadOnlyList<MilestoneDto> Milestones);

public sealed record SubtaskDto(
    Guid Id,
    string Title,
    Guid StageId,
    string StageName,
    StageCategory StageCategory,
    string StageColor,
    TaskPriority Priority,
    string? AssigneeName,
    bool IsOverdue);

public sealed record TaskDependencyDto(
    Guid Id,
    Guid TaskId,
    Guid DependsOnTaskId,
    string RelatedTaskTitle,
    string RelatedTaskStageName,
    StageCategory RelatedTaskStageCategory,
    string RelatedTaskStageColor);

public sealed record TimeEntryDto(
    Guid Id,
    Guid TaskId,
    Guid? PersonId,
    string? PersonName,
    string? PersonColor,
    decimal Hours,
    DateTime LoggedDate,
    string? Description,
    DateTime CreatedAt);

public sealed record CommentDto(
    Guid Id,
    Guid TaskId,
    Guid? AuthorId,
    string? AuthorName,
    string? AuthorColor,
    string Body,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record TaskDetailDto(
    Guid Id,
    Guid ProjectId,
    string ProjectKey,
    string ProjectName,
    string Title,
    string? Description,
    Guid StageId,
    string StageName,
    StageCategory StageCategory,
    string StageColor,
    TaskPriority Priority,
    Guid? AssigneeId,
    string? AssigneeName,
    string? AssigneeColor,
    decimal? EstimateHours,
    decimal LoggedHours,
    DateTime? StartDate,
    DateTime? DueDate,
    DateTime? CompletedAt,
    TimeSpan? Duration,
    bool IsOverdue,
    Guid? ParentTaskId,
    string? ParentTaskTitle,
    Guid? MilestoneId,
    string? MilestoneName,
    string? Tags,
    int Order,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<StageOptionDto> AllowedNextStages,
    IReadOnlyList<SubtaskDto> Subtasks,
    IReadOnlyList<TaskDependencyDto> Blockers,
    IReadOnlyList<TaskDependencyDto> Dependents,
    IReadOnlyList<TimeEntryDto> TimeEntries,
    IReadOnlyList<CommentDto> Comments);

public sealed record CreateTaskRequest(
    string Title,
    Guid? StageId = null,
    TaskPriority Priority = TaskPriority.Medium,
    string? Description = null,
    Guid? AssigneeId = null,
    decimal? EstimateHours = null,
    DateTime? StartDate = null,
    DateTime? DueDate = null,
    Guid? ParentTaskId = null,
    Guid? MilestoneId = null,
    string? Tags = null,
    int? Order = null);

public sealed record UpdateTaskRequest(
    string Title,
    string? Description,
    Guid StageId,
    TaskPriority Priority,
    Guid? AssigneeId,
    decimal? EstimateHours,
    DateTime? StartDate,
    DateTime? DueDate,
    Guid? ParentTaskId,
    Guid? MilestoneId,
    string? Tags);

public sealed record MoveTaskStageRequest(
    Guid TargetStageId,
    int? NewOrder = null);

public sealed record LogTimeRequest(
    decimal Hours,
    DateTime LoggedDate,
    Guid? PersonId = null,
    string? Description = null);

public sealed record AddCommentRequest(
    string Body,
    Guid? AuthorId = null);
