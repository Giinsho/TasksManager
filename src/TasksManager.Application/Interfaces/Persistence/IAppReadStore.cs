using TasksManager.Application.DTOs;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Interfaces.Persistence;

public interface IAppReadStore
{
    Task<DashboardDto> GetDashboardAsync(DateTime utcNow, CancellationToken ct = default);
    Task<GlobalSearchResultDto> SearchAsync(string query, int maxPerGroup = 8, CancellationToken ct = default);

    Task<IReadOnlyList<ProjectCardDto>> GetProjectsAsync(
        string? search,
        ProjectStatus? status,
        bool includeArchived,
        DateTime utcNow,
        CancellationToken ct = default);

    Task<ProjectDetailDto?> GetProjectByIdAsync(Guid projectId, CancellationToken ct = default);
    Task<ProjectOverviewDto?> GetProjectOverviewAsync(Guid projectId, DateTime utcNow, CancellationToken ct = default);
    Task<IReadOnlyList<MilestoneDto>> GetMilestonesAsync(Guid projectId, CancellationToken ct = default);
    Task<IReadOnlyList<ProjectNoteDto>> GetNotesAsync(Guid projectId, CancellationToken ct = default);
    Task<IReadOnlyList<RepositoryLinkDto>> GetRepositoryLinksAsync(Guid projectId, CancellationToken ct = default);

    Task<ProjectBoardDto?> GetBoardAsync(Guid projectId, DateTime utcNow, CancellationToken ct = default);
    Task<IReadOnlyList<TaskListItemDto>> GetTaskListAsync(Guid projectId, TaskFilterRequest filter, DateTime utcNow, CancellationToken ct = default);
    Task<ProjectTimelineDto?> GetTimelineAsync(Guid projectId, DateTime utcNow, CancellationToken ct = default);
    Task<TaskDetailDto?> GetTaskDetailAsync(Guid taskId, DateTime utcNow, CancellationToken ct = default);

    Task<IReadOnlyList<WorkflowSummaryDto>> GetWorkflowsAsync(CancellationToken ct = default);
    Task<WorkflowDetailDto?> GetWorkflowByIdAsync(Guid workflowId, CancellationToken ct = default);
    Task<WorkflowExportDto?> GetWorkflowForExportAsync(Guid workflowId, CancellationToken ct = default);

    Task<IReadOnlyList<PersonDto>> GetPeopleAsync(bool includeInactive, CancellationToken ct = default);
    Task<PersonDto?> GetPersonByIdAsync(Guid personId, CancellationToken ct = default);
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ProjectMemberDto>> GetProjectMembersAsync(Guid projectId, bool includeLeft, CancellationToken ct = default);
    Task<IReadOnlyList<PersonWorkloadDto>> GetPersonWorkloadsAsync(DateTime utcNow, CancellationToken ct = default);

    Task<IReadOnlyList<ResourceUtilizationDto>> GetResourcesWithUtilizationAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ResourceAllocationDto>> GetProjectAllocationsAsync(Guid projectId, CancellationToken ct = default);

    Task<IReadOnlyList<TestCaseDto>> GetTestCasesAsync(Guid projectId, TestCaseStatus? status, CancellationToken ct = default);
    Task<IReadOnlyList<IssueEntryDto>> GetIssuesAsync(IssueFilterRequest filter, CancellationToken ct = default);

    Task<IReadOnlyList<ChangeLogDto>> GetProjectHistoryAsync(Guid projectId, int take = 50, CancellationToken ct = default);
    Task<IReadOnlyList<ChangeLogDto>> GetEntityHistoryAsync(string entityType, string entityId, int take = 50, CancellationToken ct = default);
    Task<IReadOnlyList<ChangeLogDto>> GetRecentActivityAsync(int take = 20, CancellationToken ct = default);

    Task<WorkspaceSettingsSummaryDto> GetSettingsSummaryAsync(string currentUserDisplayName, bool isAuthenticated, CancellationToken ct = default);
}
