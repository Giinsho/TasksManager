using Microsoft.EntityFrameworkCore;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Domain.Entities;
using TasksManager.Infrastructure.Persistence;

namespace TasksManager.Infrastructure.Stores;

public sealed class AppSessionFactory : IAppSessionFactory
{
    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
    private readonly TimeProvider _timeProvider;

    public AppSessionFactory(IDbContextFactory<AppDbContext> dbContextFactory, TimeProvider timeProvider)
    {
        _dbContextFactory = dbContextFactory;
        _timeProvider = timeProvider;
    }

    public async Task<IAppSession> CreateSessionAsync(CancellationToken ct = default)
    {
        var db = await _dbContextFactory.CreateDbContextAsync(ct);
        return new AppSession(db, _timeProvider);
    }

    private sealed class AppSession : IAppSession
    {
        private readonly AppDbContext _db;
        private readonly TimeProvider _timeProvider;

        public AppSession(AppDbContext db, TimeProvider timeProvider)
        {
            _db = db;
            _timeProvider = timeProvider;
        }

        public ValueTask DisposeAsync() => _db.DisposeAsync();

        public Task<Project?> GetProjectForUpdateAsync(Guid projectId, CancellationToken ct = default)
            => _db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);

        public async Task<Workflow?> GetWorkflowForUpdateAsync(Guid workflowId, bool includeStagesAndTransitions = false, CancellationToken ct = default)
        {
            if (!includeStagesAndTransitions)
            {
                return await _db.Workflows.FirstOrDefaultAsync(w => w.Id == workflowId, ct);
            }

            return await _db.Workflows
                .Include(w => w.Stages)
                .Include(w => w.Transitions)
                .AsSplitQuery()
                .FirstOrDefaultAsync(w => w.Id == workflowId, ct);
        }

        public Task<WorkflowStage?> GetWorkflowStageForUpdateAsync(Guid stageId, CancellationToken ct = default)
            => _db.WorkflowStages.FirstOrDefaultAsync(s => s.Id == stageId, ct);

        public Task<WorkflowTransition?> GetWorkflowTransitionAsync(Guid workflowId, Guid fromStageId, Guid toStageId, CancellationToken ct = default)
            => _db.WorkflowTransitions.FirstOrDefaultAsync(
                t => t.WorkflowId == workflowId && t.FromStageId == fromStageId && t.ToStageId == toStageId,
                ct);

        public Task<TaskItem?> GetTaskForUpdateAsync(Guid taskId, CancellationToken ct = default)
            => _db.TaskItems.FirstOrDefaultAsync(t => t.Id == taskId, ct);

        public async Task<IReadOnlyList<TaskItem>> GetTasksByIdsForUpdateAsync(Guid projectId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default)
        {
            if (taskIds.Count == 0)
            {
                return [];
            }

            return await _db.TaskItems
                .Where(t => t.ProjectId == projectId && taskIds.Contains(t.Id))
                .ToListAsync(ct);
        }

        public Task<TaskDependency?> GetTaskDependencyAsync(Guid dependencyId, CancellationToken ct = default)
            => _db.TaskDependencies.FirstOrDefaultAsync(d => d.Id == dependencyId, ct);

        public Task<TaskDependency?> GetTaskDependencyByPairAsync(Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default)
            => _db.TaskDependencies.FirstOrDefaultAsync(
                d => d.TaskId == taskId && d.DependsOnTaskId == dependsOnTaskId,
                ct);

        public Task<TimeEntry?> GetTimeEntryForUpdateAsync(Guid timeEntryId, CancellationToken ct = default)
            => _db.TimeEntries.FirstOrDefaultAsync(e => e.Id == timeEntryId, ct);

        public Task<Comment?> GetCommentForUpdateAsync(Guid commentId, CancellationToken ct = default)
            => _db.Comments.FirstOrDefaultAsync(c => c.Id == commentId, ct);

        public Task<Milestone?> GetMilestoneForUpdateAsync(Guid milestoneId, CancellationToken ct = default)
            => _db.Milestones.FirstOrDefaultAsync(m => m.Id == milestoneId, ct);

        public Task<RepositoryLink?> GetRepositoryLinkForUpdateAsync(Guid repoLinkId, CancellationToken ct = default)
            => _db.RepositoryLinks.FirstOrDefaultAsync(r => r.Id == repoLinkId, ct);

        public Task<ProjectNote?> GetProjectNoteForUpdateAsync(Guid noteId, CancellationToken ct = default)
            => _db.ProjectNotes.FirstOrDefaultAsync(n => n.Id == noteId, ct);

        public Task<Person?> GetPersonForUpdateAsync(Guid personId, CancellationToken ct = default)
            => _db.People.FirstOrDefaultAsync(p => p.Id == personId, ct);

        public Task<Role?> GetRoleForUpdateAsync(Guid roleId, CancellationToken ct = default)
            => _db.Roles.FirstOrDefaultAsync(r => r.Id == roleId, ct);

        public Task<ProjectMember?> GetProjectMemberForUpdateAsync(Guid memberId, CancellationToken ct = default)
            => _db.ProjectMembers.FirstOrDefaultAsync(m => m.Id == memberId, ct);

        public Task<Resource?> GetResourceForUpdateAsync(Guid resourceId, CancellationToken ct = default)
            => _db.Resources.FirstOrDefaultAsync(r => r.Id == resourceId, ct);

        public Task<ResourceAllocation?> GetResourceAllocationForUpdateAsync(Guid allocationId, CancellationToken ct = default)
            => _db.ResourceAllocations.FirstOrDefaultAsync(a => a.Id == allocationId, ct);

        public Task<TestCase?> GetTestCaseForUpdateAsync(Guid testCaseId, CancellationToken ct = default)
            => _db.TestCases.FirstOrDefaultAsync(t => t.Id == testCaseId, ct);

        public Task<IssueEntry?> GetIssueEntryForUpdateAsync(Guid issueId, CancellationToken ct = default)
            => _db.IssueEntries.FirstOrDefaultAsync(i => i.Id == issueId, ct);

        public Task<bool> ProjectExistsAsync(Guid projectId, CancellationToken ct = default)
            => _db.Projects.AnyAsync(p => p.Id == projectId, ct);

        public Task<bool> ProjectKeyExistsAsync(string normalizedKey, Guid? excludeProjectId = null, CancellationToken ct = default)
            => _db.Projects.AnyAsync(
                p => p.Key == normalizedKey && (!excludeProjectId.HasValue || p.Id != excludeProjectId.Value),
                ct);

        public Task<bool> ProjectHasTasksAsync(Guid projectId, CancellationToken ct = default)
            => _db.TaskItems.AnyAsync(t => t.ProjectId == projectId, ct);

        public Task<bool> WorkflowExistsAsync(Guid workflowId, CancellationToken ct = default)
            => _db.Workflows.AnyAsync(w => w.Id == workflowId, ct);

        public Task<bool> WorkflowHasProjectsAsync(Guid workflowId, CancellationToken ct = default)
            => _db.Projects.AnyAsync(p => p.WorkflowId == workflowId, ct);

        public Task<bool> StageHasTasksAsync(Guid stageId, CancellationToken ct = default)
            => _db.TaskItems.AnyAsync(t => t.StageId == stageId, ct);

        public Task<int> CountTasksInStageAsync(Guid projectId, Guid stageId, Guid? excludeTaskId = null, CancellationToken ct = default)
            => _db.TaskItems.CountAsync(
                t => t.ProjectId == projectId && t.StageId == stageId && (!excludeTaskId.HasValue || t.Id != excludeTaskId.Value),
                ct);

        public async Task<int> GetMaxTaskOrderInStageAsync(Guid projectId, Guid stageId, CancellationToken ct = default)
        {
            var max = await _db.TaskItems
                .Where(t => t.ProjectId == projectId && t.StageId == stageId)
                .Select(t => (int?)t.Order)
                .MaxAsync(ct);

            return max ?? -1;
        }

        public async Task<IReadOnlyList<WorkflowStage>> GetWorkflowStagesAsync(Guid workflowId, CancellationToken ct = default)
            => await _db.WorkflowStages
                .Where(s => s.WorkflowId == workflowId)
                .OrderBy(s => s.Order)
                .ToListAsync(ct);

        public async Task<IReadOnlyList<WorkflowTransition>> GetWorkflowTransitionsAsync(Guid workflowId, CancellationToken ct = default)
            => await _db.WorkflowTransitions
                .AsNoTracking()
                .Where(t => t.WorkflowId == workflowId)
                .ToListAsync(ct);

        public async Task<IReadOnlyList<(Guid TaskId, Guid DependsOnTaskId)>> GetProjectDependencyEdgesAsync(Guid projectId, CancellationToken ct = default)
        {
            var edges = await _db.TaskDependencies
                .AsNoTracking()
                .Where(d => d.Task.ProjectId == projectId)
                .Select(d => new { d.TaskId, d.DependsOnTaskId })
                .ToListAsync(ct);

            return edges.Select(e => (e.TaskId, e.DependsOnTaskId)).ToList();
        }

        public async Task<IReadOnlyDictionary<Guid, Guid?>> GetProjectParentMapAsync(Guid projectId, CancellationToken ct = default)
        {
            var pairs = await _db.TaskItems
                .AsNoTracking()
                .Where(t => t.ProjectId == projectId)
                .Select(t => new { t.Id, t.ParentTaskId })
                .ToListAsync(ct);

            return pairs.ToDictionary(p => p.Id, p => p.ParentTaskId);
        }

        public Task<bool> PersonExistsAsync(Guid personId, CancellationToken ct = default)
            => _db.People.AnyAsync(p => p.Id == personId, ct);

        public async Task<bool> PersonEmailExistsAsync(string email, Guid? excludePersonId = null, CancellationToken ct = default)
        {
            var normalized = email.Trim().ToLowerInvariant();
            return await _db.People.AnyAsync(
                p => p.Email != null
                    && p.Email.ToLower() == normalized
                    && (!excludePersonId.HasValue || p.Id != excludePersonId.Value),
                ct);
        }

        public Task<bool> RoleExistsAsync(Guid roleId, CancellationToken ct = default)
            => _db.Roles.AnyAsync(r => r.Id == roleId, ct);

        public async Task<bool> RoleNameExistsAsync(string name, Guid? excludeRoleId = null, CancellationToken ct = default)
        {
            var normalized = name.Trim().ToLowerInvariant();
            return await _db.Roles.AnyAsync(
                r => r.Name.ToLower() == normalized && (!excludeRoleId.HasValue || r.Id != excludeRoleId.Value),
                ct);
        }

        public Task<bool> RoleHasMembersAsync(Guid roleId, CancellationToken ct = default)
            => _db.ProjectMembers.AnyAsync(m => m.RoleId == roleId, ct);

        public Task<bool> HasActiveMembershipAsync(Guid projectId, Guid personId, Guid? excludeMemberId = null, CancellationToken ct = default)
            => _db.ProjectMembers.AnyAsync(
                m => m.ProjectId == projectId
                    && m.PersonId == personId
                    && m.LeftAt == null
                    && (!excludeMemberId.HasValue || m.Id != excludeMemberId.Value),
                ct);

        public Task<bool> ResourceExistsAsync(Guid resourceId, CancellationToken ct = default)
            => _db.Resources.AnyAsync(r => r.Id == resourceId, ct);

        public Task<bool> ResourceHasAllocationsAsync(Guid resourceId, CancellationToken ct = default)
            => _db.ResourceAllocations.AnyAsync(a => a.ResourceId == resourceId, ct);

        public Task<bool> MilestoneBelongsToProjectAsync(Guid milestoneId, Guid projectId, CancellationToken ct = default)
            => _db.Milestones.AnyAsync(m => m.Id == milestoneId && m.ProjectId == projectId, ct);

        public Task<bool> TaskBelongsToProjectAsync(Guid taskId, Guid projectId, CancellationToken ct = default)
            => _db.TaskItems.AnyAsync(t => t.Id == taskId && t.ProjectId == projectId, ct);

        public void Add<TEntity>(TEntity entity) where TEntity : class
            => _db.Set<TEntity>().Add(entity);

        public void Remove<TEntity>(TEntity entity) where TEntity : class
            => _db.Set<TEntity>().Remove(entity);

        public async Task RemoveTaskDependenciesForTaskAsync(Guid taskId, CancellationToken ct = default)
        {
            var deps = await _db.TaskDependencies
                .Where(d => d.TaskId == taskId || d.DependsOnTaskId == taskId)
                .ToListAsync(ct);

            if (deps.Count > 0)
            {
                _db.TaskDependencies.RemoveRange(deps);
            }
        }

        public async Task RemoveProjectTaskDependenciesAsync(Guid projectId, CancellationToken ct = default)
        {
            var projectTaskIds = await _db.TaskItems
                .AsNoTracking()
                .Where(t => t.ProjectId == projectId)
                .Select(t => t.Id)
                .ToListAsync(ct);

            if (projectTaskIds.Count == 0)
            {
                return;
            }

            var deps = await _db.TaskDependencies
                .Where(d => projectTaskIds.Contains(d.TaskId) || projectTaskIds.Contains(d.DependsOnTaskId))
                .ToListAsync(ct);

            if (deps.Count > 0)
            {
                _db.TaskDependencies.RemoveRange(deps);
            }
        }

        public async Task ClearSubtaskParentsAsync(Guid parentTaskId, CancellationToken ct = default)
        {
            var subtasks = await _db.TaskItems
                .Where(t => t.ParentTaskId == parentTaskId)
                .ToListAsync(ct);

            var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
            foreach (var subtask in subtasks)
            {
                subtask.UpdateParentTask(null, utcNow);
            }
        }

        public async Task RemoveTransitionsForStageAsync(Guid stageId, CancellationToken ct = default)
        {
            var transitions = await _db.WorkflowTransitions
                .Where(t => t.FromStageId == stageId || t.ToStageId == stageId)
                .ToListAsync(ct);

            if (transitions.Count > 0)
            {
                _db.WorkflowTransitions.RemoveRange(transitions);
            }
        }

        public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(action);
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await action(ct);
            await tx.CommitAsync(ct);
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
            => _db.SaveChangesAsync(ct);

        public async Task ResetAndSeedDemoDataAsync(CancellationToken ct = default)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            await _db.TaskItems.ExecuteUpdateAsync(
                s => s.SetProperty(t => t.ParentTaskId, (Guid?)null),
                ct);

            await _db.TaskDependencies.ExecuteDeleteAsync(ct);
            await _db.TimeEntries.ExecuteDeleteAsync(ct);
            await _db.Comments.ExecuteDeleteAsync(ct);
            await _db.TestCases.ExecuteDeleteAsync(ct);
            await _db.IssueEntries.ExecuteDeleteAsync(ct);
            await _db.TaskItems.ExecuteDeleteAsync(ct);
            await _db.Milestones.ExecuteDeleteAsync(ct);
            await _db.ProjectMembers.ExecuteDeleteAsync(ct);
            await _db.ResourceAllocations.ExecuteDeleteAsync(ct);
            await _db.RepositoryLinks.ExecuteDeleteAsync(ct);
            await _db.ProjectNotes.ExecuteDeleteAsync(ct);
            await _db.Projects.ExecuteDeleteAsync(ct);
            await _db.WorkflowTransitions.ExecuteDeleteAsync(ct);
            await _db.WorkflowStages.ExecuteDeleteAsync(ct);
            await _db.Workflows.ExecuteDeleteAsync(ct);
            await _db.Roles.ExecuteDeleteAsync(ct);
            await _db.People.ExecuteDeleteAsync(ct);
            await _db.Resources.ExecuteDeleteAsync(ct);
            await _db.ChangeLogs.ExecuteDeleteAsync(ct);

            _db.ChangeTracker.Clear();

            await DbSeeder.SeedAsync(_db, _timeProvider, ct);
            await tx.CommitAsync(ct);
        }
    }
}
