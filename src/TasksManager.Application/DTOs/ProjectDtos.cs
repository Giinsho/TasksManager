using TasksManager.Domain.Enums;

namespace TasksManager.Application.DTOs;

public sealed record MemberAvatarDto(
    Guid PersonId,
    string FullName,
    string AvatarColor,
    string RoleName);

public sealed record ProjectCardDto(
    Guid Id,
    string Name,
    string Key,
    string? Description,
    ProjectStatus Status,
    DateTime? StartDate,
    DateTime? DueDate,
    string Color,
    Guid WorkflowId,
    string WorkflowName,
    int TotalTaskCount,
    int DoneTaskCount,
    int ProgressPercent,
    int OverdueTaskCount,
    int OpenWarningCount,
    int OpenErrorCount,
    IReadOnlyList<MemberAvatarDto> MemberAvatars,
    DateTime UpdatedAt);

public sealed record ProjectDetailDto(
    Guid Id,
    string Name,
    string Key,
    string? Description,
    ProjectStatus Status,
    DateTime? StartDate,
    DateTime? DueDate,
    string Color,
    Guid WorkflowId,
    string WorkflowName,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateProjectRequest(
    string Name,
    string Key,
    Guid WorkflowId,
    string? Description = null,
    ProjectStatus Status = ProjectStatus.Planning,
    DateTime? StartDate = null,
    DateTime? DueDate = null,
    string Color = "#8b5cf6");

public sealed record UpdateProjectRequest(
    string Name,
    string Key,
    Guid WorkflowId,
    string? Description,
    ProjectStatus Status,
    DateTime? StartDate,
    DateTime? DueDate,
    string Color);

public sealed record StageTaskCountDto(
    Guid StageId,
    string StageName,
    StageCategory Category,
    string Color,
    int Order,
    int? WipLimit,
    int TaskCount);

public sealed record MilestoneDto(
    Guid Id,
    Guid ProjectId,
    string Name,
    string? Description,
    DateTime? DueDate,
    bool IsCompleted,
    int TaskCount,
    int CompletedTaskCount,
    DateTime CreatedAt);

public sealed record SaveMilestoneRequest(
    string Name,
    string? Description = null,
    DateTime? DueDate = null,
    bool IsCompleted = false);

public sealed record ProjectOverviewDto(
    Guid ProjectId,
    int TotalTaskCount,
    int TodoCount,
    int InProgressCount,
    int DoneCount,
    int OverdueTaskCount,
    int ProgressPercent,
    decimal TotalEstimatedHours,
    decimal TotalLoggedHours,
    int ActiveMemberCount,
    int OpenIssueCount,
    int PassingTestCount,
    int TotalTestCount,
    IReadOnlyList<StageTaskCountDto> StageBreakdown,
    IReadOnlyList<MilestoneDto> Milestones);

public sealed record ProjectNoteDto(
    Guid Id,
    Guid ProjectId,
    string Title,
    string Body,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record SaveProjectNoteRequest(
    string Title,
    string Body);

public sealed record RepositoryLinkDto(
    Guid Id,
    Guid ProjectId,
    string Url,
    RepositoryProvider Provider,
    string DefaultBranch,
    string? Notes);

public sealed record SaveRepositoryLinkRequest(
    string Url,
    RepositoryProvider Provider = RepositoryProvider.GitHub,
    string DefaultBranch = "main",
    string? Notes = null);
