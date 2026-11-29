using Microsoft.EntityFrameworkCore;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Application.Services;
using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Infrastructure.Stores;

public sealed class AppReadStore : IAppReadStore
{
    private readonly IDbContextFactory<Persistence.AppDbContext> _dbFactory;

    public AppReadStore(IDbContextFactory<Persistence.AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<DashboardDto> GetDashboardAsync(DateTime utcNow, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var projectCards = await BuildProjectCardsAsync(db, search: null, status: null, includeArchived: false, utcNow, ct);
        var totalProjectCount = await db.Projects.AsNoTracking().CountAsync(ct);
        var activeProjectCount = projectCards.Count(p => p.Status == ProjectStatus.Active);

        var openTasks = await db.TaskItems
            .AsNoTracking()
            .Where(t => t.Project.Status != ProjectStatus.Archived
                && t.Stage.Category != StageCategory.Done
                && t.CompletedAt == null)
            .Select(t => new { t.DueDate, t.CompletedAt, StageCategory = t.Stage.Category })
            .ToListAsync(ct);

        var openTaskCount = openTasks.Count;
        var overdueTaskCount = openTasks.Count(t => ComputeIsOverdue(t.DueDate, t.CompletedAt, t.StageCategory, utcNow));

        var openIssues = await db.IssueEntries
            .AsNoTracking()
            .Where(i => i.Project.Status != ProjectStatus.Archived && i.Status != IssueStatus.Resolved)
            .Select(i => i.Severity)
            .ToListAsync(ct);

        var openIssueCount = openIssues.Count;
        var criticalOrErrorIssueCount = openIssues.Count(s => s is IssueSeverity.Critical or IssueSeverity.Error);

        var recentActivity = await QueryChangeLogsAsync(db, projectId: null, entityType: null, entityId: null, take: 15, ct);

        return new DashboardDto(
            activeProjectCount,
            totalProjectCount,
            openTaskCount,
            overdueTaskCount,
            openIssueCount,
            criticalOrErrorIssueCount,
            projectCards,
            recentActivity);
    }

    public async Task<GlobalSearchResultDto> SearchAsync(string query, int maxPerGroup = 8, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var term = query.Trim().ToLowerInvariant();

        var projects = await db.Projects
            .AsNoTracking()
            .Where(p => p.Name.ToLower().Contains(term)
                || p.Key.ToLower().Contains(term)
                || (p.Description != null && p.Description.ToLower().Contains(term)))
            .OrderBy(p => p.Name)
            .Take(maxPerGroup)
            .Select(p => new SearchHitDto(
                p.Id,
                $"{p.Key} — {p.Name}",
                p.Status.ToString(),
                p.Key,
                p.Color,
                p.Id))
            .ToListAsync(ct);

        var tasks = await db.TaskItems
            .AsNoTracking()
            .Where(t => t.Title.ToLower().Contains(term)
                || (t.Tags != null && t.Tags.ToLower().Contains(term))
                || (t.Description != null && t.Description.ToLower().Contains(term)))
            .OrderByDescending(t => t.UpdatedAt)
            .Take(maxPerGroup)
            .Select(t => new SearchHitDto(
                t.Id,
                t.Title,
                $"{t.Project.Key} · {t.Stage.Name}",
                t.Priority.ToString(),
                t.Stage.Color,
                t.ProjectId))
            .ToListAsync(ct);

        var people = await db.People
            .AsNoTracking()
            .Where(p => p.FullName.ToLower().Contains(term)
                || (p.Email != null && p.Email.ToLower().Contains(term))
                || (p.Title != null && p.Title.ToLower().Contains(term)))
            .OrderBy(p => p.FullName)
            .Take(maxPerGroup)
            .Select(p => new SearchHitDto(
                p.Id,
                p.FullName,
                p.Title ?? p.Email,
                p.IsActive ? "Active" : "Inactive",
                p.AvatarColor,
                null))
            .ToListAsync(ct);

        var issues = await db.IssueEntries
            .AsNoTracking()
            .Where(i => i.Title.ToLower().Contains(term)
                || (i.Details != null && i.Details.ToLower().Contains(term))
                || (i.Source != null && i.Source.ToLower().Contains(term)))
            .OrderByDescending(i => i.CreatedAt)
            .Take(maxPerGroup)
            .Select(i => new SearchHitDto(
                i.Id,
                i.Title,
                $"{i.Project.Key} · {i.Status}",
                i.Severity.ToString(),
                i.Project.Color,
                i.ProjectId))
            .ToListAsync(ct);

        return new GlobalSearchResultDto(query, projects, tasks, people, issues);
    }

    public async Task<IReadOnlyList<ProjectCardDto>> GetProjectsAsync(
        string? search,
        ProjectStatus? status,
        bool includeArchived,
        DateTime utcNow,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await BuildProjectCardsAsync(db, search, status, includeArchived, utcNow, ct);
    }

    public async Task<ProjectDetailDto?> GetProjectByIdAsync(Guid projectId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Projects
            .AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => new ProjectDetailDto(
                p.Id,
                p.Name,
                p.Key,
                p.Description,
                p.Status,
                p.StartDate,
                p.DueDate,
                p.Color,
                p.WorkflowId,
                p.Workflow.Name,
                p.CreatedAt,
                p.UpdatedAt))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ProjectOverviewDto?> GetProjectOverviewAsync(Guid projectId, DateTime utcNow, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var project = await db.Projects
            .AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => new { p.Id, p.WorkflowId })
            .FirstOrDefaultAsync(ct);

        if (project is null)
        {
            return null;
        }

        var stages = await db.WorkflowStages
            .AsNoTracking()
            .Where(s => s.WorkflowId == project.WorkflowId)
            .OrderBy(s => s.Order)
            .Select(s => new { s.Id, s.Name, s.Category, s.Color, s.Order, s.WipLimit })
            .ToListAsync(ct);

        var tasks = await db.TaskItems
            .AsNoTracking()
            .Where(t => t.ProjectId == projectId)
            .Select(t => new
            {
                t.Id,
                t.StageId,
                StageCategory = t.Stage.Category,
                t.DueDate,
                t.CompletedAt,
                t.EstimateHours
            })
            .ToListAsync(ct);

        var timeEntries = await db.TimeEntries
            .AsNoTracking()
            .Where(e => e.Task.ProjectId == projectId)
            .Select(e => e.Hours)
            .ToListAsync(ct);

        var activeMemberCount = await db.ProjectMembers
            .AsNoTracking()
            .CountAsync(m => m.ProjectId == projectId && m.LeftAt == null, ct);

        var openIssueCount = await db.IssueEntries
            .AsNoTracking()
            .CountAsync(i => i.ProjectId == projectId && i.Status != IssueStatus.Resolved, ct);

        var testStatuses = await db.TestCases
            .AsNoTracking()
            .Where(tc => tc.ProjectId == projectId)
            .Select(tc => tc.Status)
            .ToListAsync(ct);

        var milestones = await GetMilestonesInternalAsync(db, projectId, ct);

        var taskCountsByStage = tasks
            .GroupBy(t => t.StageId)
            .ToDictionary(g => g.Key, g => g.Count());

        var stageBreakdown = stages
            .Select(s => new StageTaskCountDto(
                s.Id,
                s.Name,
                s.Category,
                s.Color,
                s.Order,
                s.WipLimit,
                taskCountsByStage.GetValueOrDefault(s.Id, 0)))
            .ToList();

        var totalTasks = tasks.Count;
        var todoCount = tasks.Count(t => t.StageCategory == StageCategory.Todo);
        var inProgressCount = tasks.Count(t => t.StageCategory == StageCategory.InProgress);
        var doneCount = tasks.Count(t => t.StageCategory == StageCategory.Done);
        var overdueCount = tasks.Count(t => ComputeIsOverdue(t.DueDate, t.CompletedAt, t.StageCategory, utcNow));
        var progressPercent = totalTasks > 0 ? (int)Math.Round(doneCount * 100.0 / totalTasks) : 0;

        var totalEstimated = tasks.Sum(t => t.EstimateHours ?? 0m);
        var totalLogged = timeEntries.Sum();

        return new ProjectOverviewDto(
            projectId,
            totalTasks,
            todoCount,
            inProgressCount,
            doneCount,
            overdueCount,
            progressPercent,
            totalEstimated,
            totalLogged,
            activeMemberCount,
            openIssueCount,
            testStatuses.Count(s => s == TestCaseStatus.Passing),
            testStatuses.Count,
            stageBreakdown,
            milestones);
    }

    public async Task<IReadOnlyList<MilestoneDto>> GetMilestonesAsync(Guid projectId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await GetMilestonesInternalAsync(db, projectId, ct);
    }

    public async Task<IReadOnlyList<ProjectNoteDto>> GetNotesAsync(Guid projectId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.ProjectNotes
            .AsNoTracking()
            .Where(n => n.ProjectId == projectId)
            .OrderByDescending(n => n.UpdatedAt)
            .Select(n => new ProjectNoteDto(n.Id, n.ProjectId, n.Title, n.Body, n.CreatedAt, n.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<RepositoryLinkDto>> GetRepositoryLinksAsync(Guid projectId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.RepositoryLinks
            .AsNoTracking()
            .Where(r => r.ProjectId == projectId)
            .OrderBy(r => r.Provider)
            .ThenBy(r => r.Url)
            .Select(r => new RepositoryLinkDto(r.Id, r.ProjectId, r.Url, r.Provider, r.DefaultBranch, r.Notes))
            .ToListAsync(ct);
    }

    public async Task<ProjectBoardDto?> GetBoardAsync(Guid projectId, DateTime utcNow, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var project = await db.Projects
            .AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => new { p.Id, p.Name, p.WorkflowId, WorkflowName = p.Workflow.Name })
            .FirstOrDefaultAsync(ct);

        if (project is null)
        {
            return null;
        }

        var stages = await db.WorkflowStages
            .AsNoTracking()
            .Where(s => s.WorkflowId == project.WorkflowId)
            .OrderBy(s => s.Order)
            .Select(s => new { s.Id, s.Name, s.Category, s.Color, s.Order, s.WipLimit })
            .ToListAsync(ct);

        var transitions = await db.WorkflowTransitions
            .AsNoTracking()
            .Where(t => t.WorkflowId == project.WorkflowId)
            .Select(t => new AllowedTransitionDto(t.FromStageId, t.ToStageId, t.Name))
            .ToListAsync(ct);

        var tasks = await db.TaskItems
            .AsNoTracking()
            .Where(t => t.ProjectId == projectId)
            .OrderBy(t => t.Order)
            .ThenBy(t => t.CreatedAt)
            .Select(t => new
            {
                t.Id,
                t.ProjectId,
                t.Title,
                t.StageId,
                StageName = t.Stage.Name,
                StageCategory = t.Stage.Category,
                StageColor = t.Stage.Color,
                t.Priority,
                t.AssigneeId,
                AssigneeName = t.Assignee != null ? t.Assignee.FullName : null,
                AssigneeColor = t.Assignee != null ? t.Assignee.AvatarColor : null,
                t.EstimateHours,
                t.StartDate,
                t.DueDate,
                t.CompletedAt,
                t.ParentTaskId,
                t.MilestoneId,
                MilestoneName = t.Milestone != null ? t.Milestone.Name : null,
                t.Tags,
                t.Order
            })
            .ToListAsync(ct);

        var taskIds = tasks.Select(t => t.Id).ToList();

        var loggedByTask = taskIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : (await db.TimeEntries
                .AsNoTracking()
                .Where(e => taskIds.Contains(e.TaskId))
                .Select(e => new { e.TaskId, e.Hours })
                .ToListAsync(ct))
                .GroupBy(e => e.TaskId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Hours));

        var subtasks = await db.TaskItems
            .AsNoTracking()
            .Where(t => t.ProjectId == projectId && t.ParentTaskId != null)
            .Select(t => new { ParentId = t.ParentTaskId!.Value, StageCategory = t.Stage.Category })
            .ToListAsync(ct);

        var subtaskStats = subtasks
            .GroupBy(s => s.ParentId)
            .ToDictionary(
                g => g.Key,
                g => (Total: g.Count(), Done: g.Count(x => x.StageCategory == StageCategory.Done)));

        var blockerCounts = taskIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await db.TaskDependencies
                .AsNoTracking()
                .Where(d => taskIds.Contains(d.TaskId))
                .GroupBy(d => d.TaskId)
                .Select(g => new { TaskId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TaskId, x => x.Count, ct);

        var commentCounts = taskIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await db.Comments
                .AsNoTracking()
                .Where(c => taskIds.Contains(c.TaskId))
                .GroupBy(c => c.TaskId)
                .Select(g => new { TaskId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TaskId, x => x.Count, ct);

        var cardsByStage = tasks
            .Select(t =>
            {
                var st = subtaskStats.GetValueOrDefault(t.Id, (Total: 0, Done: 0));
                return new TaskCardDto(
                    t.Id,
                    t.ProjectId,
                    t.Title,
                    t.StageId,
                    t.StageName,
                    t.StageCategory,
                    t.StageColor,
                    t.Priority,
                    t.AssigneeId,
                    t.AssigneeName,
                    t.AssigneeColor,
                    t.EstimateHours,
                    loggedByTask.GetValueOrDefault(t.Id, 0m),
                    t.StartDate,
                    t.DueDate,
                    t.CompletedAt,
                    ComputeDuration(t.StartDate, t.DueDate),
                    ComputeIsOverdue(t.DueDate, t.CompletedAt, t.StageCategory, utcNow),
                    t.ParentTaskId,
                    t.MilestoneId,
                    t.MilestoneName,
                    t.Tags,
                    t.Order,
                    st.Total,
                    st.Done,
                    blockerCounts.GetValueOrDefault(t.Id, 0),
                    commentCounts.GetValueOrDefault(t.Id, 0));
            })
            .GroupBy(c => c.StageId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<TaskCardDto>)g.ToList());

        var columns = stages
            .Select(s =>
            {
                var colTasks = cardsByStage.GetValueOrDefault(s.Id, []);
                var count = colTasks.Count;
                return new BoardColumnDto(
                    s.Id,
                    s.Name,
                    s.Category,
                    s.Color,
                    s.Order,
                    s.WipLimit,
                    count,
                    s.WipLimit.HasValue && count >= s.WipLimit.Value,
                    s.WipLimit.HasValue && count > s.WipLimit.Value,
                    colTasks);
            })
            .ToList();

        return new ProjectBoardDto(
            project.Id,
            project.Name,
            project.WorkflowId,
            project.WorkflowName,
            columns,
            transitions);
    }

    public async Task<IReadOnlyList<TaskListItemDto>> GetTaskListAsync(Guid projectId, TaskFilterRequest filter, DateTime utcNow, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var query = db.TaskItems
            .AsNoTracking()
            .Where(t => t.ProjectId == projectId);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(t => t.Title.ToLower().Contains(term)
                || (t.Tags != null && t.Tags.ToLower().Contains(term)));
        }

        if (filter.StageId.HasValue)
        {
            query = query.Where(t => t.StageId == filter.StageId.Value);
        }

        if (filter.Priority.HasValue)
        {
            query = query.Where(t => t.Priority == filter.Priority.Value);
        }

        if (filter.AssigneeId.HasValue)
        {
            query = query.Where(t => t.AssigneeId == filter.AssigneeId.Value);
        }

        if (filter.MilestoneId.HasValue)
        {
            query = query.Where(t => t.MilestoneId == filter.MilestoneId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var tagTerm = filter.Tag.Trim().ToLowerInvariant();
            query = query.Where(t => t.Tags != null && t.Tags.ToLower().Contains(tagTerm));
        }

        var rows = await query
            .Select(t => new
            {
                t.Id,
                t.ProjectId,
                t.Title,
                t.StageId,
                StageName = t.Stage.Name,
                StageCategory = t.Stage.Category,
                StageColor = t.Stage.Color,
                StageOrder = t.Stage.Order,
                t.Priority,
                t.AssigneeId,
                AssigneeName = t.Assignee != null ? t.Assignee.FullName : null,
                AssigneeColor = t.Assignee != null ? t.Assignee.AvatarColor : null,
                t.EstimateHours,
                t.StartDate,
                t.DueDate,
                t.CompletedAt,
                t.ParentTaskId,
                ParentTaskTitle = t.ParentTask != null ? t.ParentTask.Title : null,
                t.MilestoneId,
                MilestoneName = t.Milestone != null ? t.Milestone.Name : null,
                t.Tags,
                t.Order,
                t.CreatedAt,
                t.UpdatedAt
            })
            .ToListAsync(ct);

        var taskIds = rows.Select(r => r.Id).ToList();
        var loggedByTask = taskIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : (await db.TimeEntries
                .AsNoTracking()
                .Where(e => taskIds.Contains(e.TaskId))
                .Select(e => new { e.TaskId, e.Hours })
                .ToListAsync(ct))
                .GroupBy(e => e.TaskId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Hours));

        var items = rows
            .Select(t => (
                Item: new TaskListItemDto(
                    t.Id,
                    t.ProjectId,
                    t.Title,
                    t.StageId,
                    t.StageName,
                    t.StageCategory,
                    t.StageColor,
                    t.Priority,
                    t.AssigneeId,
                    t.AssigneeName,
                    t.AssigneeColor,
                    t.EstimateHours,
                    loggedByTask.GetValueOrDefault(t.Id, 0m),
                    t.StartDate,
                    t.DueDate,
                    t.CompletedAt,
                    ComputeDuration(t.StartDate, t.DueDate),
                    ComputeIsOverdue(t.DueDate, t.CompletedAt, t.StageCategory, utcNow),
                    t.ParentTaskId,
                    t.ParentTaskTitle,
                    t.MilestoneId,
                    t.MilestoneName,
                    t.Tags,
                    t.Order,
                    t.CreatedAt,
                    t.UpdatedAt),
                t.StageOrder))
            .Where(x => !filter.OverdueOnly || x.Item.IsOverdue);

        var sortBy = (filter.SortBy ?? "Order").Trim().ToLowerInvariant();
        var ordered = sortBy switch
        {
            "title" => filter.SortDescending
                ? items.OrderByDescending(x => x.Item.Title, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order)
                : items.OrderBy(x => x.Item.Title, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order),
            "priority" => filter.SortDescending
                ? items.OrderByDescending(x => x.Item.Priority).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order)
                : items.OrderBy(x => x.Item.Priority).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order),
            "duedate" => filter.SortDescending
                ? items.OrderByDescending(x => x.Item.DueDate ?? DateTime.MinValue).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order)
                : items.OrderBy(x => x.Item.DueDate ?? DateTime.MaxValue).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order),
            "stage" => filter.SortDescending
                ? items.OrderByDescending(x => x.StageOrder).ThenBy(x => x.Item.Order).ThenBy(x => x.Item.CreatedAt)
                : items.OrderBy(x => x.StageOrder).ThenBy(x => x.Item.Order).ThenBy(x => x.Item.CreatedAt),
            "estimatehours" => filter.SortDescending
                ? items.OrderByDescending(x => x.Item.EstimateHours ?? -1m).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order)
                : items.OrderBy(x => x.Item.EstimateHours ?? decimal.MaxValue).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order),
            "loggedhours" => filter.SortDescending
                ? items.OrderByDescending(x => x.Item.LoggedHours).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order)
                : items.OrderBy(x => x.Item.LoggedHours).ThenBy(x => x.StageOrder).ThenBy(x => x.Item.Order),
            _ => filter.SortDescending
                ? items.OrderByDescending(x => x.StageOrder).ThenByDescending(x => x.Item.Order).ThenByDescending(x => x.Item.CreatedAt)
                : items.OrderBy(x => x.StageOrder).ThenBy(x => x.Item.Order).ThenBy(x => x.Item.CreatedAt)
        };

        return ordered.Select(x => x.Item).ToList();
    }

    public async Task<ProjectTimelineDto?> GetTimelineAsync(Guid projectId, DateTime utcNow, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        if (!await db.Projects.AsNoTracking().AnyAsync(p => p.Id == projectId, ct))
        {
            return null;
        }

        var allTasks = await GetTaskListAsync(projectId, new TaskFilterRequest(), utcNow, ct);
        var milestones = await GetMilestonesInternalAsync(db, projectId, ct);

        var scheduled = new List<TimelineTaskDto>();
        var unscheduled = new List<TaskListItemDto>();

        foreach (var t in allTasks)
        {
            if (t.StartDate.HasValue && t.DueDate.HasValue)
            {
                scheduled.Add(new TimelineTaskDto(
                    t.Id,
                    t.Title,
                    t.StageId,
                    t.StageName,
                    t.StageCategory,
                    t.StageColor,
                    t.Priority,
                    t.AssigneeName,
                    t.AssigneeColor,
                    t.StartDate.Value,
                    t.DueDate.Value,
                    t.Duration ?? TimeSpan.Zero,
                    t.IsOverdue,
                    t.MilestoneId));
            }
            else
            {
                unscheduled.Add(t);
            }
        }

        scheduled = scheduled.OrderBy(t => t.StartDate).ThenBy(t => t.DueDate).ToList();

        var milestoneDates = milestones
            .Where(m => m.DueDate.HasValue)
            .Select(m => m.DueDate!.Value)
            .ToList();

        var minCandidates = scheduled.Select(t => t.StartDate).Concat(milestoneDates).ToList();
        var maxCandidates = scheduled.Select(t => t.DueDate).Concat(milestoneDates).ToList();

        DateTime? timelineStart = minCandidates.Count > 0 ? minCandidates.Min() : null;
        DateTime? timelineEnd = maxCandidates.Count > 0 ? maxCandidates.Max() : null;

        return new ProjectTimelineDto(projectId, timelineStart, timelineEnd, scheduled, unscheduled, milestones);
    }

    public async Task<TaskDetailDto?> GetTaskDetailAsync(Guid taskId, DateTime utcNow, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var task = await db.TaskItems
            .AsNoTracking()
            .Where(t => t.Id == taskId)
            .Select(t => new
            {
                t.Id,
                t.ProjectId,
                ProjectKey = t.Project.Key,
                ProjectName = t.Project.Name,
                WorkflowId = t.Project.WorkflowId,
                t.Title,
                t.Description,
                t.StageId,
                StageName = t.Stage.Name,
                StageCategory = t.Stage.Category,
                StageColor = t.Stage.Color,
                t.Priority,
                t.AssigneeId,
                AssigneeName = t.Assignee != null ? t.Assignee.FullName : null,
                AssigneeColor = t.Assignee != null ? t.Assignee.AvatarColor : null,
                t.EstimateHours,
                t.StartDate,
                t.DueDate,
                t.CompletedAt,
                t.ParentTaskId,
                ParentTaskTitle = t.ParentTask != null ? t.ParentTask.Title : null,
                t.MilestoneId,
                MilestoneName = t.Milestone != null ? t.Milestone.Name : null,
                t.Tags,
                t.Order,
                t.CreatedAt,
                t.UpdatedAt
            })
            .FirstOrDefaultAsync(ct);

        if (task is null)
        {
            return null;
        }

        var allowedNextStages = await db.WorkflowTransitions
            .AsNoTracking()
            .Where(tr => tr.WorkflowId == task.WorkflowId && tr.FromStageId == task.StageId)
            .OrderBy(tr => tr.ToStage.Order)
            .Select(tr => new StageOptionDto(
                tr.ToStage.Id,
                tr.ToStage.Name,
                tr.ToStage.Category,
                tr.ToStage.Color,
                tr.ToStage.Order,
                tr.ToStage.WipLimit,
                tr.Name))
            .ToListAsync(ct);

        var subtaskRows = await db.TaskItems
            .AsNoTracking()
            .Where(st => st.ParentTaskId == taskId)
            .OrderBy(st => st.Order)
            .Select(st => new
            {
                st.Id,
                st.Title,
                st.StageId,
                StageName = st.Stage.Name,
                StageCategory = st.Stage.Category,
                StageColor = st.Stage.Color,
                st.Priority,
                AssigneeName = st.Assignee != null ? st.Assignee.FullName : null,
                st.DueDate,
                st.CompletedAt
            })
            .ToListAsync(ct);

        var subtasks = subtaskRows
            .Select(st => new SubtaskDto(
                st.Id,
                st.Title,
                st.StageId,
                st.StageName,
                st.StageCategory,
                st.StageColor,
                st.Priority,
                st.AssigneeName,
                ComputeIsOverdue(st.DueDate, st.CompletedAt, st.StageCategory, utcNow)))
            .ToList();

        var blockers = await db.TaskDependencies
            .AsNoTracking()
            .Where(d => d.TaskId == taskId)
            .Select(d => new TaskDependencyDto(
                d.Id,
                d.TaskId,
                d.DependsOnTaskId,
                d.DependsOnTask.Title,
                d.DependsOnTask.Stage.Name,
                d.DependsOnTask.Stage.Category,
                d.DependsOnTask.Stage.Color))
            .ToListAsync(ct);

        var dependents = await db.TaskDependencies
            .AsNoTracking()
            .Where(d => d.DependsOnTaskId == taskId)
            .Select(d => new TaskDependencyDto(
                d.Id,
                d.TaskId,
                d.DependsOnTaskId,
                d.Task.Title,
                d.Task.Stage.Name,
                d.Task.Stage.Category,
                d.Task.Stage.Color))
            .ToListAsync(ct);

        var timeEntries = await db.TimeEntries
            .AsNoTracking()
            .Where(e => e.TaskId == taskId)
            .OrderByDescending(e => e.LoggedDate)
            .ThenByDescending(e => e.CreatedAt)
            .Select(e => new TimeEntryDto(
                e.Id,
                e.TaskId,
                e.PersonId,
                e.Person != null ? e.Person.FullName : null,
                e.Person != null ? e.Person.AvatarColor : null,
                e.Hours,
                e.LoggedDate,
                e.Description,
                e.CreatedAt))
            .ToListAsync(ct);

        var comments = await db.Comments
            .AsNoTracking()
            .Where(c => c.TaskId == taskId)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new CommentDto(
                c.Id,
                c.TaskId,
                c.AuthorId,
                c.Author != null ? c.Author.FullName : null,
                c.Author != null ? c.Author.AvatarColor : null,
                c.Body,
                c.CreatedAt,
                c.UpdatedAt))
            .ToListAsync(ct);

        var loggedHours = timeEntries.Sum(e => e.Hours);

        return new TaskDetailDto(
            task.Id,
            task.ProjectId,
            task.ProjectKey,
            task.ProjectName,
            task.Title,
            task.Description,
            task.StageId,
            task.StageName,
            task.StageCategory,
            task.StageColor,
            task.Priority,
            task.AssigneeId,
            task.AssigneeName,
            task.AssigneeColor,
            task.EstimateHours,
            loggedHours,
            task.StartDate,
            task.DueDate,
            task.CompletedAt,
            ComputeDuration(task.StartDate, task.DueDate),
            ComputeIsOverdue(task.DueDate, task.CompletedAt, task.StageCategory, utcNow),
            task.ParentTaskId,
            task.ParentTaskTitle,
            task.MilestoneId,
            task.MilestoneName,
            task.Tags,
            task.Order,
            task.CreatedAt,
            task.UpdatedAt,
            allowedNextStages,
            subtasks,
            blockers,
            dependents,
            timeEntries,
            comments);
    }

    public async Task<IReadOnlyList<WorkflowSummaryDto>> GetWorkflowsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Workflows
            .AsNoTracking()
            .OrderBy(w => w.Name)
            .Select(w => new WorkflowSummaryDto(
                w.Id,
                w.Name,
                w.Description,
                w.IsTemplate,
                w.Stages.Count,
                w.Transitions.Count,
                w.Projects.Count,
                w.CreatedAt,
                w.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task<WorkflowDetailDto?> GetWorkflowByIdAsync(Guid workflowId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var workflow = await db.Workflows
            .AsNoTracking()
            .Where(w => w.Id == workflowId)
            .Select(w => new
            {
                w.Id,
                w.Name,
                w.Description,
                w.IsTemplate,
                ProjectCount = w.Projects.Count,
                w.CreatedAt,
                w.UpdatedAt
            })
            .FirstOrDefaultAsync(ct);

        if (workflow is null)
        {
            return null;
        }

        var stages = await db.WorkflowStages
            .AsNoTracking()
            .Where(s => s.WorkflowId == workflowId)
            .OrderBy(s => s.Order)
            .Select(s => new WorkflowStageDto(s.Id, s.WorkflowId, s.Name, s.Category, s.Color, s.Order, s.WipLimit))
            .ToListAsync(ct);

        var transitions = await db.WorkflowTransitions
            .AsNoTracking()
            .Where(t => t.WorkflowId == workflowId)
            .OrderBy(t => t.FromStage.Order)
            .ThenBy(t => t.ToStage.Order)
            .Select(t => new WorkflowTransitionDto(
                t.Id,
                t.WorkflowId,
                t.FromStageId,
                t.FromStage.Name,
                t.ToStageId,
                t.ToStage.Name,
                t.Name))
            .ToListAsync(ct);

        return new WorkflowDetailDto(
            workflow.Id,
            workflow.Name,
            workflow.Description,
            workflow.IsTemplate,
            workflow.ProjectCount,
            workflow.CreatedAt,
            workflow.UpdatedAt,
            stages,
            transitions);
    }

    public async Task<WorkflowExportDto?> GetWorkflowForExportAsync(Guid workflowId, CancellationToken ct = default)
    {
        var detail = await GetWorkflowByIdAsync(workflowId, ct);
        if (detail is null)
        {
            return null;
        }

        var stages = detail.Stages
            .OrderBy(s => s.Order)
            .Select(s => new WorkflowStageExportDto(s.Name, s.Category, s.Color, s.Order, s.WipLimit))
            .ToList();

        var transitions = detail.Transitions
            .Select(t => new WorkflowTransitionExportDto(t.FromStageName, t.ToStageName, t.Name))
            .ToList();

        return new WorkflowExportDto(
            Domain.Rules.WorkflowImportRules.SupportedSchemaVersion,
            detail.Name,
            detail.Description,
            stages,
            transitions);
    }

    public async Task<IReadOnlyList<PersonDto>> GetPeopleAsync(bool includeInactive, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.People.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        return await query
            .OrderBy(p => p.FullName)
            .Select(p => new PersonDto(
                p.Id,
                p.FullName,
                p.Email,
                p.Title,
                p.AvatarColor,
                p.CapacityHoursPerWeek,
                p.IsActive,
                p.IdentityUserId,
                p.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<PersonDto?> GetPersonByIdAsync(Guid personId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.People
            .AsNoTracking()
            .Where(p => p.Id == personId)
            .Select(p => new PersonDto(
                p.Id,
                p.FullName,
                p.Email,
                p.Title,
                p.AvatarColor,
                p.CapacityHoursPerWeek,
                p.IsActive,
                p.IdentityUserId,
                p.CreatedAt))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Roles
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto(
                r.Id,
                r.Name,
                r.Color,
                r.Description,
                r.ProjectMembers.Count(m => m.LeftAt == null)))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ProjectMemberDto>> GetProjectMembersAsync(Guid projectId, bool includeLeft, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.ProjectMembers
            .AsNoTracking()
            .Where(m => m.ProjectId == projectId);

        if (!includeLeft)
        {
            query = query.Where(m => m.LeftAt == null);
        }

        var rows = await query
            .OrderBy(m => m.LeftAt != null)
            .ThenBy(m => m.Person.FullName)
            .Select(m => new
            {
                m.Id,
                m.ProjectId,
                m.PersonId,
                PersonName = m.Person.FullName,
                PersonTitle = m.Person.Title,
                PersonAvatarColor = m.Person.AvatarColor,
                m.RoleId,
                RoleName = m.Role.Name,
                RoleColor = m.Role.Color,
                m.JoinedAt,
                m.LeftAt,
                m.AllocationPercent
            })
            .ToListAsync(ct);

        return rows
            .Select(m => new ProjectMemberDto(
                m.Id,
                m.ProjectId,
                m.PersonId,
                m.PersonName,
                m.PersonTitle,
                m.PersonAvatarColor,
                m.RoleId,
                m.RoleName,
                m.RoleColor,
                m.JoinedAt,
                m.LeftAt,
                m.AllocationPercent,
                !m.LeftAt.HasValue))
            .ToList();
    }

    public async Task<IReadOnlyList<PersonWorkloadDto>> GetPersonWorkloadsAsync(DateTime utcNow, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var people = await db.People
            .AsNoTracking()
            .OrderBy(p => p.FullName)
            .Select(p => new
            {
                p.Id,
                p.FullName,
                p.Email,
                p.Title,
                p.AvatarColor,
                p.CapacityHoursPerWeek,
                p.IsActive
            })
            .ToListAsync(ct);

        var activeMemberships = await db.ProjectMembers
            .AsNoTracking()
            .Where(m => m.LeftAt == null
                && (m.Project.Status == ProjectStatus.Planning
                    || m.Project.Status == ProjectStatus.Active
                    || m.Project.Status == ProjectStatus.OnHold))
            .Select(m => new
            {
                m.PersonId,
                m.ProjectId,
                ProjectKey = m.Project.Key,
                ProjectName = m.Project.Name,
                ProjectColor = m.Project.Color,
                ProjectStatus = m.Project.Status,
                RoleName = m.Role.Name,
                RoleColor = m.Role.Color,
                m.AllocationPercent
            })
            .ToListAsync(ct);

        var openAssignedTasks = await db.TaskItems
            .AsNoTracking()
            .Where(t => t.AssigneeId != null
                && (t.Project.Status == ProjectStatus.Planning
                    || t.Project.Status == ProjectStatus.Active
                    || t.Project.Status == ProjectStatus.OnHold)
                && t.Stage.Category != StageCategory.Done
                && t.CompletedAt == null)
            .Select(t => new
            {
                AssigneeId = t.AssigneeId!.Value,
                t.DueDate,
                t.CompletedAt,
                StageCategory = t.Stage.Category,
                t.EstimateHours
            })
            .ToListAsync(ct);

        var timeEntries = await db.TimeEntries
            .AsNoTracking()
            .Where(e => e.PersonId != null)
            .Select(e => new { PersonId = e.PersonId!.Value, e.Hours })
            .ToListAsync(ct);

        var membershipsByPerson = activeMemberships
            .GroupBy(m => m.PersonId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var tasksByPerson = openAssignedTasks
            .GroupBy(t => t.AssigneeId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var loggedByPerson = timeEntries
            .GroupBy(e => e.PersonId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Hours));

        return people
            .Select(p =>
            {
                var mems = membershipsByPerson.GetValueOrDefault(p.Id, []);
                var totalAlloc = mems.Sum(m => m.AllocationPercent);
                var allocatedHours = Math.Round(p.CapacityHoursPerWeek * totalAlloc / 100m, 2);

                var personTasks = tasksByPerson.GetValueOrDefault(p.Id, []);
                var overdueCount = personTasks.Count(t => ComputeIsOverdue(t.DueDate, t.CompletedAt, t.StageCategory, utcNow));
                var openEstimated = personTasks.Sum(t => t.EstimateHours ?? 0m);

                var activeProjects = mems
                    .OrderByDescending(m => m.AllocationPercent)
                    .Select(m => new PersonActiveProjectAllocationDto(
                        m.ProjectId,
                        m.ProjectKey,
                        m.ProjectName,
                        m.ProjectColor,
                        m.ProjectStatus,
                        m.RoleName,
                        m.RoleColor,
                        m.AllocationPercent))
                    .ToList();

                return new PersonWorkloadDto(
                    p.Id,
                    p.FullName,
                    p.Email,
                    p.Title,
                    p.AvatarColor,
                    p.CapacityHoursPerWeek,
                    p.IsActive,
                    totalAlloc,
                    totalAlloc > 100,
                    allocatedHours,
                    personTasks.Count,
                    overdueCount,
                    openEstimated,
                    loggedByPerson.GetValueOrDefault(p.Id, 0m),
                    activeProjects);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<ResourceUtilizationDto>> GetResourcesWithUtilizationAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var resources = await db.Resources
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new
            {
                r.Id,
                r.Name,
                r.Type,
                r.Capacity,
                r.Unit,
                r.CostPerUnit,
                r.Notes
            })
            .ToListAsync(ct);

        var allocations = await db.ResourceAllocations
            .AsNoTracking()
            .Where(a => a.Project.Status == ProjectStatus.Planning
                || a.Project.Status == ProjectStatus.Active
                || a.Project.Status == ProjectStatus.OnHold)
            .Select(a => new { a.ResourceId, a.AllocatedAmount })
            .ToListAsync(ct);

        var allocByResource = allocations
            .GroupBy(a => a.ResourceId)
            .ToDictionary(g => g.Key, g => (Total: g.Sum(x => x.AllocatedAmount), Count: g.Count()));

        return resources
            .Select(r =>
            {
                var (totalAllocated, count) = allocByResource.GetValueOrDefault(r.Id, (Total: 0m, Count: 0));
                var remaining = r.Capacity - totalAllocated;
                var utilization = r.Capacity > 0m
                    ? Math.Round(totalAllocated / r.Capacity * 100m, 1)
                    : 0m;
                var cost = Math.Round(totalAllocated * r.CostPerUnit, 2);

                return new ResourceUtilizationDto(
                    r.Id,
                    r.Name,
                    r.Type,
                    r.Capacity,
                    r.Unit,
                    r.CostPerUnit,
                    r.Notes,
                    totalAllocated,
                    remaining,
                    utilization,
                    totalAllocated > r.Capacity,
                    cost,
                    count);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<ResourceAllocationDto>> GetProjectAllocationsAsync(Guid projectId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var rows = await db.ResourceAllocations
            .AsNoTracking()
            .Where(a => a.ProjectId == projectId)
            .OrderBy(a => a.Resource.Name)
            .Select(a => new
            {
                a.Id,
                a.ProjectId,
                ProjectKey = a.Project.Key,
                ProjectName = a.Project.Name,
                a.ResourceId,
                ResourceName = a.Resource.Name,
                ResourceType = a.Resource.Type,
                ResourceUnit = a.Resource.Unit,
                ResourceCapacity = a.Resource.Capacity,
                ResourceCostPerUnit = a.Resource.CostPerUnit,
                a.AllocatedAmount,
                a.StartDate,
                a.EndDate,
                a.Notes
            })
            .ToListAsync(ct);

        return rows
            .Select(a => new ResourceAllocationDto(
                a.Id,
                a.ProjectId,
                a.ProjectKey,
                a.ProjectName,
                a.ResourceId,
                a.ResourceName,
                a.ResourceType,
                a.ResourceUnit,
                a.ResourceCapacity,
                a.ResourceCostPerUnit,
                a.AllocatedAmount,
                Math.Round(a.AllocatedAmount * a.ResourceCostPerUnit, 2),
                a.StartDate,
                a.EndDate,
                a.Notes))
            .ToList();
    }

    public async Task<IReadOnlyList<TestCaseDto>> GetTestCasesAsync(Guid projectId, TestCaseStatus? status, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.TestCases
            .AsNoTracking()
            .Where(tc => tc.ProjectId == projectId);

        if (status.HasValue)
        {
            query = query.Where(tc => tc.Status == status.Value);
        }

        return await query
            .OrderByDescending(tc => tc.UpdatedAt)
            .Select(tc => new TestCaseDto(
                tc.Id,
                tc.ProjectId,
                tc.TaskId,
                tc.Task != null ? tc.Task.Title : null,
                tc.Name,
                tc.Target,
                tc.Status,
                tc.Notes,
                tc.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<IssueEntryDto>> GetIssuesAsync(IssueFilterRequest filter, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.IssueEntries.AsNoTracking();

        if (!filter.IncludeArchivedProjects)
        {
            query = query.Where(i => i.Project.Status != ProjectStatus.Archived);
        }

        if (filter.ProjectId.HasValue)
        {
            query = query.Where(i => i.ProjectId == filter.ProjectId.Value);
        }

        if (filter.Severity.HasValue)
        {
            query = query.Where(i => i.Severity == filter.Severity.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(i => i.Status == filter.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(i => i.Title.ToLower().Contains(term)
                || (i.Details != null && i.Details.ToLower().Contains(term))
                || (i.Source != null && i.Source.ToLower().Contains(term)));
        }

        return await query
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new IssueEntryDto(
                i.Id,
                i.ProjectId,
                i.Project.Key,
                i.Project.Name,
                i.Project.Color,
                i.TaskId,
                i.Task != null ? i.Task.Title : null,
                i.Severity,
                i.Title,
                i.Details,
                i.Source,
                i.Status,
                i.CreatedAt,
                i.ResolvedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ChangeLogDto>> GetProjectHistoryAsync(Guid projectId, int take = 50, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await QueryChangeLogsAsync(db, projectId, null, null, take, ct);
    }

    public async Task<IReadOnlyList<ChangeLogDto>> GetEntityHistoryAsync(string entityType, string entityId, int take = 50, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await QueryChangeLogsAsync(db, null, entityType, entityId, take, ct);
    }

    public async Task<IReadOnlyList<ChangeLogDto>> GetRecentActivityAsync(int take = 20, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await QueryChangeLogsAsync(db, null, null, null, take, ct);
    }

    public async Task<WorkspaceSettingsSummaryDto> GetSettingsSummaryAsync(
        string currentUserDisplayName,
        bool isAuthenticated,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        return new WorkspaceSettingsSummaryDto(
            currentUserDisplayName,
            isAuthenticated,
            "Single-user mode (ASP.NET Identity ApplicationUser v2 stub ready)",
            "SQLite",
            await db.Projects.AsNoTracking().CountAsync(ct),
            await db.TaskItems.AsNoTracking().CountAsync(ct),
            await db.Workflows.AsNoTracking().CountAsync(ct),
            await db.People.AsNoTracking().CountAsync(ct),
            await db.Resources.AsNoTracking().CountAsync(ct),
            await db.IssueEntries.AsNoTracking().CountAsync(ct),
            await db.ChangeLogs.AsNoTracking().CountAsync(ct));
    }

    private static async Task<IReadOnlyList<ProjectCardDto>> BuildProjectCardsAsync(
        Persistence.AppDbContext db,
        string? search,
        ProjectStatus? status,
        bool includeArchived,
        DateTime utcNow,
        CancellationToken ct)
    {
        var query = db.Projects.AsNoTracking();

        if (!includeArchived && status != ProjectStatus.Archived)
        {
            query = query.Where(p => p.Status != ProjectStatus.Archived);
        }

        if (status.HasValue)
        {
            query = query.Where(p => p.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p => p.Name.ToLower().Contains(term)
                || p.Key.ToLower().Contains(term)
                || (p.Description != null && p.Description.ToLower().Contains(term)));
        }

        var projects = await query
            .OrderBy(p => p.Status == ProjectStatus.Active ? 0 : 1)
            .ThenByDescending(p => p.UpdatedAt)
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Key,
                p.Description,
                p.Status,
                p.StartDate,
                p.DueDate,
                p.Color,
                p.WorkflowId,
                WorkflowName = p.Workflow.Name,
                p.UpdatedAt
            })
            .ToListAsync(ct);

        if (projects.Count == 0)
        {
            return [];
        }

        var projectIds = projects.Select(p => p.Id).ToList();

        var tasks = await db.TaskItems
            .AsNoTracking()
            .Where(t => projectIds.Contains(t.ProjectId))
            .Select(t => new
            {
                t.ProjectId,
                StageCategory = t.Stage.Category,
                t.DueDate,
                t.CompletedAt
            })
            .ToListAsync(ct);

        var openIssues = await db.IssueEntries
            .AsNoTracking()
            .Where(i => projectIds.Contains(i.ProjectId) && i.Status != IssueStatus.Resolved)
            .Select(i => new { i.ProjectId, i.Severity })
            .ToListAsync(ct);

        var members = await db.ProjectMembers
            .AsNoTracking()
            .Where(m => projectIds.Contains(m.ProjectId) && m.LeftAt == null)
            .Select(m => new
            {
                m.ProjectId,
                m.PersonId,
                m.Person.FullName,
                m.Person.AvatarColor,
                RoleName = m.Role.Name
            })
            .ToListAsync(ct);

        var tasksByProject = tasks.GroupBy(t => t.ProjectId).ToDictionary(g => g.Key, g => g.ToList());
        var issuesByProject = openIssues.GroupBy(i => i.ProjectId).ToDictionary(g => g.Key, g => g.ToList());
        var membersByProject = members.GroupBy(m => m.ProjectId).ToDictionary(
            g => g.Key,
            g => (IReadOnlyList<MemberAvatarDto>)g
                .Select(m => new MemberAvatarDto(m.PersonId, m.FullName, m.AvatarColor, m.RoleName))
                .ToList());

        return projects
            .Select(p =>
            {
                var pTasks = tasksByProject.GetValueOrDefault(p.Id, []);
                var totalTasks = pTasks.Count;
                var doneTasks = pTasks.Count(t => t.StageCategory == StageCategory.Done);
                var progress = totalTasks > 0 ? (int)Math.Round(doneTasks * 100.0 / totalTasks) : 0;
                var overdue = pTasks.Count(t => ComputeIsOverdue(t.DueDate, t.CompletedAt, t.StageCategory, utcNow));

                var pIssues = issuesByProject.GetValueOrDefault(p.Id, []);
                var warnings = pIssues.Count(i => i.Severity == IssueSeverity.Warning);
                var errors = pIssues.Count(i => i.Severity is IssueSeverity.Error or IssueSeverity.Critical);

                return new ProjectCardDto(
                    p.Id,
                    p.Name,
                    p.Key,
                    p.Description,
                    p.Status,
                    p.StartDate,
                    p.DueDate,
                    p.Color,
                    p.WorkflowId,
                    p.WorkflowName,
                    totalTasks,
                    doneTasks,
                    progress,
                    overdue,
                    warnings,
                    errors,
                    membersByProject.GetValueOrDefault(p.Id, []),
                    p.UpdatedAt);
            })
            .ToList();
    }

    private static async Task<IReadOnlyList<MilestoneDto>> GetMilestonesInternalAsync(
        Persistence.AppDbContext db,
        Guid projectId,
        CancellationToken ct)
    {
        var milestones = await db.Milestones
            .AsNoTracking()
            .Where(m => m.ProjectId == projectId)
            .OrderBy(m => m.DueDate ?? DateTime.MaxValue)
            .ThenBy(m => m.Name)
            .Select(m => new
            {
                m.Id,
                m.ProjectId,
                m.Name,
                m.Description,
                m.DueDate,
                m.IsCompleted,
                m.CreatedAt,
                TaskCount = m.Tasks.Count,
                CompletedTaskCount = m.Tasks.Count(t => t.Stage.Category == StageCategory.Done)
            })
            .ToListAsync(ct);

        return milestones
            .Select(m => new MilestoneDto(
                m.Id,
                m.ProjectId,
                m.Name,
                m.Description,
                m.DueDate,
                m.IsCompleted,
                m.TaskCount,
                m.CompletedTaskCount,
                m.CreatedAt))
            .ToList();
    }

    private static async Task<IReadOnlyList<ChangeLogDto>> QueryChangeLogsAsync(
        Persistence.AppDbContext db,
        Guid? projectId,
        string? entityType,
        string? entityId,
        int take,
        CancellationToken ct)
    {
        var query = db.ChangeLogs.AsNoTracking();

        if (projectId.HasValue)
        {
            query = query.Where(c => c.ProjectId == projectId.Value);
        }

        if (!string.IsNullOrWhiteSpace(entityType))
        {
            query = query.Where(c => c.EntityType == entityType);
        }

        if (!string.IsNullOrWhiteSpace(entityId))
        {
            query = query.Where(c => c.EntityId == entityId);
        }

        var rows = await query
            .OrderByDescending(c => c.Timestamp)
            .ThenByDescending(c => c.Id)
            .Take(take)
            .ToListAsync(ct);

        var projectIds = rows
            .Where(r => r.ProjectId.HasValue)
            .Select(r => r.ProjectId!.Value)
            .Distinct()
            .ToList();

        var projectMap = projectIds.Count == 0
            ? new Dictionary<Guid, (string Key, string Name)>()
            : await db.Projects
                .AsNoTracking()
                .Where(p => projectIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Key, p.Name })
                .ToDictionaryAsync(p => p.Id, p => (p.Key, p.Name), ct);

        return rows
            .Select(r =>
            {
                string? projectKey = null;
                string? projectName = null;
                if (r.ProjectId.HasValue && projectMap.TryGetValue(r.ProjectId.Value, out var projInfo))
                {
                    projectKey = projInfo.Key;
                    projectName = projInfo.Name;
                }

                var diffs = ChangeLogDiffParser.ParseFieldDiffs(r.FieldDiffJson);
                var summary = ChangeLogDiffParser.BuildSummary(r.EntityType, r.Action, diffs);

                return new ChangeLogDto(
                    r.Id,
                    r.EntityType,
                    r.EntityId,
                    r.ProjectId,
                    projectKey,
                    projectName,
                    r.Action,
                    r.Timestamp,
                    r.ActorName,
                    r.ActorId,
                    diffs,
                    r.FieldDiffJson,
                    summary);
            })
            .ToList();
    }

    private static TimeSpan? ComputeDuration(DateTime? startDate, DateTime? dueDate)
    {
        if (!startDate.HasValue || !dueDate.HasValue)
        {
            return null;
        }

        return UtcDateTime.Normalize(dueDate.Value) - UtcDateTime.Normalize(startDate.Value);
    }

    private static bool ComputeIsOverdue(
        DateTime? dueDate,
        DateTime? completedAt,
        StageCategory stageCategory,
        DateTime utcNow)
    {
        if (!dueDate.HasValue || completedAt.HasValue || stageCategory == StageCategory.Done)
        {
            return false;
        }

        var normalizedDue = UtcDateTime.Normalize(dueDate.Value).Date;
        var normalizedNow = UtcDateTime.Normalize(utcNow).Date;
        return normalizedDue < normalizedNow;
    }
}
