namespace TasksManager.Application.DTOs;

public sealed record WorkspaceSettingsSummaryDto(
    string CurrentUserDisplayName,
    bool IsAuthenticated,
    string IdentityStatus,
    string DatabaseProvider,
    int ProjectCount,
    int TaskCount,
    int WorkflowCount,
    int PeopleCount,
    int ResourceCount,
    int IssueCount,
    int ChangeLogCount);
