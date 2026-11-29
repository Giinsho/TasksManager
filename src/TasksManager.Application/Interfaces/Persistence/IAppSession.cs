using TasksManager.Domain.Entities;

namespace TasksManager.Application.Interfaces.Persistence;

public interface IAppSession : IAsyncDisposable
{
    Task<Project?> GetProjectForUpdateAsync(Guid projectId, CancellationToken ct = default);
    Task<Workflow?> GetWorkflowForUpdateAsync(Guid workflowId, bool includeStagesAndTransitions = false, CancellationToken ct = default);
    Task<WorkflowStage?> GetWorkflowStageForUpdateAsync(Guid stageId, CancellationToken ct = default);
    Task<WorkflowTransition?> GetWorkflowTransitionAsync(Guid workflowId, Guid fromStageId, Guid toStageId, CancellationToken ct = default);
    Task<TaskItem?> GetTaskForUpdateAsync(Guid taskId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetTasksByIdsForUpdateAsync(Guid projectId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default);
    Task<TaskDependency?> GetTaskDependencyAsync(Guid dependencyId, CancellationToken ct = default);
    Task<TaskDependency?> GetTaskDependencyByPairAsync(Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default);
    Task<TimeEntry?> GetTimeEntryForUpdateAsync(Guid timeEntryId, CancellationToken ct = default);
    Task<Comment?> GetCommentForUpdateAsync(Guid commentId, CancellationToken ct = default);
    Task<Milestone?> GetMilestoneForUpdateAsync(Guid milestoneId, CancellationToken ct = default);
    Task<RepositoryLink?> GetRepositoryLinkForUpdateAsync(Guid repoLinkId, CancellationToken ct = default);
    Task<ProjectNote?> GetProjectNoteForUpdateAsync(Guid noteId, CancellationToken ct = default);
    Task<Person?> GetPersonForUpdateAsync(Guid personId, CancellationToken ct = default);
    Task<Role?> GetRoleForUpdateAsync(Guid roleId, CancellationToken ct = default);
    Task<ProjectMember?> GetProjectMemberForUpdateAsync(Guid memberId, CancellationToken ct = default);
    Task<Resource?> GetResourceForUpdateAsync(Guid resourceId, CancellationToken ct = default);
    Task<ResourceAllocation?> GetResourceAllocationForUpdateAsync(Guid allocationId, CancellationToken ct = default);
    Task<TestCase?> GetTestCaseForUpdateAsync(Guid testCaseId, CancellationToken ct = default);
    Task<IssueEntry?> GetIssueEntryForUpdateAsync(Guid issueId, CancellationToken ct = default);

    Task<bool> ProjectExistsAsync(Guid projectId, CancellationToken ct = default);
    Task<bool> ProjectKeyExistsAsync(string normalizedKey, Guid? excludeProjectId = null, CancellationToken ct = default);
    Task<bool> ProjectHasTasksAsync(Guid projectId, CancellationToken ct = default);
    Task<bool> WorkflowExistsAsync(Guid workflowId, CancellationToken ct = default);
    Task<bool> WorkflowHasProjectsAsync(Guid workflowId, CancellationToken ct = default);
    Task<bool> StageHasTasksAsync(Guid stageId, CancellationToken ct = default);
    Task<int> CountTasksInStageAsync(Guid projectId, Guid stageId, Guid? excludeTaskId = null, CancellationToken ct = default);
    Task<int> GetMaxTaskOrderInStageAsync(Guid projectId, Guid stageId, CancellationToken ct = default);
    Task<IReadOnlyList<WorkflowStage>> GetWorkflowStagesAsync(Guid workflowId, CancellationToken ct = default);
    Task<IReadOnlyList<WorkflowTransition>> GetWorkflowTransitionsAsync(Guid workflowId, CancellationToken ct = default);
    Task<IReadOnlyList<(Guid TaskId, Guid DependsOnTaskId)>> GetProjectDependencyEdgesAsync(Guid projectId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, Guid?>> GetProjectParentMapAsync(Guid projectId, CancellationToken ct = default);
    Task<bool> PersonExistsAsync(Guid personId, CancellationToken ct = default);
    Task<bool> PersonEmailExistsAsync(string email, Guid? excludePersonId = null, CancellationToken ct = default);
    Task<bool> RoleExistsAsync(Guid roleId, CancellationToken ct = default);
    Task<bool> RoleNameExistsAsync(string name, Guid? excludeRoleId = null, CancellationToken ct = default);
    Task<bool> RoleHasMembersAsync(Guid roleId, CancellationToken ct = default);
    Task<bool> HasActiveMembershipAsync(Guid projectId, Guid personId, Guid? excludeMemberId = null, CancellationToken ct = default);
    Task<bool> ResourceExistsAsync(Guid resourceId, CancellationToken ct = default);
    Task<bool> ResourceHasAllocationsAsync(Guid resourceId, CancellationToken ct = default);
    Task<bool> MilestoneBelongsToProjectAsync(Guid milestoneId, Guid projectId, CancellationToken ct = default);
    Task<bool> TaskBelongsToProjectAsync(Guid taskId, Guid projectId, CancellationToken ct = default);

    void Add<TEntity>(TEntity entity) where TEntity : class;
    void Remove<TEntity>(TEntity entity) where TEntity : class;
    Task RemoveTaskDependenciesForTaskAsync(Guid taskId, CancellationToken ct = default);
    Task RemoveProjectTaskDependenciesAsync(Guid projectId, CancellationToken ct = default);
    Task ClearSubtaskParentsAsync(Guid parentTaskId, CancellationToken ct = default);
    Task RemoveTransitionsForStageAsync(Guid stageId, CancellationToken ct = default);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task ResetAndSeedDemoDataAsync(CancellationToken ct = default);
}
