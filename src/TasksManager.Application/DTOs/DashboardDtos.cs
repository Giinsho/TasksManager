using TasksManager.Domain.Enums;

namespace TasksManager.Application.DTOs;

public sealed record DashboardDto(
    int ActiveProjectCount,
    int TotalProjectCount,
    int OpenTaskCount,
    int OverdueTaskCount,
    int OpenIssueCount,
    int CriticalOrErrorIssueCount,
    IReadOnlyList<ProjectCardDto> Projects,
    IReadOnlyList<ChangeLogDto> RecentActivity);

public sealed record SearchHitDto(
    Guid Id,
    string Title,
    string? Subtitle,
    string? BadgeText,
    string? BadgeColor,
    Guid? ProjectId);

public sealed record GlobalSearchResultDto(
    string Query,
    IReadOnlyList<SearchHitDto> Projects,
    IReadOnlyList<SearchHitDto> Tasks,
    IReadOnlyList<SearchHitDto> People,
    IReadOnlyList<SearchHitDto> Issues);
