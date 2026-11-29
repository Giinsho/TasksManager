using Microsoft.EntityFrameworkCore;
using TasksManager.Application.DTOs;
using TasksManager.Application.Tests.Fixtures;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;
using TasksManager.Infrastructure.Persistence;

namespace TasksManager.Application.Tests;

public sealed class AuditInterceptorQualityAndSettingsTests : IAsyncLifetime
{
    private readonly TestWorkspace _ws = new();

    public Task InitializeAsync() => _ws.InitializeAsync();
    public Task DisposeAsync() => _ws.DisposeAsync();

    [Fact]
    public async Task AuditInterceptor_LogsDiffsResolvesIndirectProjectIdsSkipsNoOpAndSurvivesProjectDelete()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Audit Flow", null, true,
            [new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null)],
            []));

        var person = await _ws.PeopleService.CreatePersonAsync(new SavePersonRequest("Auditor", "aud@acme.local"));
        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Audit Proj", "AUD", wf.Id, Status: ProjectStatus.Planning));
        var task1 = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest("Task 1"));
        var task2 = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest("Task 2"));

        // Indirect project-owned entities: TimeEntry, Comment, TaskDependency
        var time = await _ws.TaskService.LogTimeAsync(task1.Id, new LogTimeRequest(3.0m, _ws.Time.GetUtcNow().UtcDateTime, person.Id, "Work"));
        var comment = await _ws.TaskService.AddCommentAsync(task1.Id, new AddCommentRequest("Initial note", person.Id));
        var dep = await _ws.TaskService.AddDependencyAsync(task2.Id, task1.Id);

        // Update Project -> verify enum string diff & field diff
        await _ws.ProjectService.UpdateProjectAsync(project.Id, new UpdateProjectRequest(
            "Audit Proj Renamed", "AUD", wf.Id, "Added description", ProjectStatus.Active, null, null, "#22d3ee"));

        // No-op update where only UpdatedAt changes -> must NOT emit ChangeLog row
        var countBeforeNoOp = (await _ws.ChangeLogService.GetProjectHistoryAsync(project.Id, 200)).Count;
        await using (var db = _ws.CreateDbContext())
        {
            var trackedProj = await db.Projects.FirstAsync(p => p.Id == project.Id);
            _ws.Time.Advance(TimeSpan.FromMinutes(5));
            trackedProj.Touch(_ws.Time.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync();
        }
        var countAfterNoOp = (await _ws.ChangeLogService.GetProjectHistoryAsync(project.Id, 200)).Count;
        Assert.Equal(countBeforeNoOp, countAfterNoOp);

        // Verify global entity has ProjectId == null
        var personHistory = await _ws.ChangeLogService.GetEntityHistoryAsync(nameof(Person), person.Id.ToString());
        Assert.Single(personHistory);
        Assert.Null(personHistory[0].ProjectId);
        Assert.Equal(AuditAction.Created, personHistory[0].Action);

        // Verify indirect ProjectIds resolved
        var projectHistory = await _ws.ChangeLogService.GetProjectHistoryAsync(project.Id, 200);
        Assert.Contains(projectHistory, h => h.EntityType == nameof(TimeEntry) && h.EntityId == time.Id.ToString() && h.ProjectId == project.Id);
        Assert.Contains(projectHistory, h => h.EntityType == nameof(Comment) && h.EntityId == comment.Id.ToString() && h.ProjectId == project.Id);
        Assert.Contains(projectHistory, h => h.EntityType == nameof(TaskDependency) && h.EntityId == dep.Id.ToString() && h.ProjectId == project.Id);

        // Verify Updated diff has string enum names and camelCase keys
        var projectUpdateLog = projectHistory.Single(h => h.EntityType == nameof(Project) && h.Action == AuditAction.Updated);
        Assert.Contains(projectUpdateLog.FieldDiffs, d => d.FieldName == "name" && d.OldValue == "Audit Proj" && d.NewValue == "Audit Proj Renamed");
        Assert.Contains(projectUpdateLog.FieldDiffs, d => d.FieldName == "status" && d.OldValue == "Planning" && d.NewValue == "Active");
        Assert.DoesNotContain(projectUpdateLog.FieldDiffs, d => d.FieldName == "updatedAt");

        // Zero ChangeLog self-recursion
        Assert.DoesNotContain(await _ws.ChangeLogService.GetRecentActivityAsync(200), h => h.EntityType == nameof(ChangeLog));

        // Delete Project -> ChangeLogs survive with ProjectId intact and ProjectKey/ProjectName null
        await _ws.ProjectService.DeleteProjectAsync(project.Id);
        var survivingLogs = await _ws.ChangeLogService.GetProjectHistoryAsync(project.Id, 200);
        Assert.NotEmpty(survivingLogs);
        Assert.Contains(survivingLogs, h => h.EntityType == nameof(Project) && h.Action == AuditAction.Deleted);
        Assert.All(survivingLogs, h => Assert.Null(h.ProjectKey));
    }

    [Fact]
    public async Task QualityService_TestCasesAndIssues_FilterCrossProjectAndValidateTaskOwnership()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Q Flow", null, true,
            [new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null)],
            []));

        var p1 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Alpha", "ALP", wf.Id, Status: ProjectStatus.Active));
        var p2 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Beta", "BET", wf.Id, Status: ProjectStatus.Archived));
        var t1 = await _ws.TaskService.CreateTaskAsync(p1.Id, new CreateTaskRequest("Alpha Task"));
        var t2 = await _ws.TaskService.CreateTaskAsync(p2.Id, new CreateTaskRequest("Beta Task"));

        // Cross-project TaskId rejected
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.QualityService.CreateTestCaseAsync(p1.Id, new SaveTestCaseRequest("TC", "Target", TestCaseStatus.ToWrite, t2.Id)));
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.QualityService.CreateIssueAsync(p1.Id, new SaveIssueEntryRequest(IssueSeverity.Error, "Err", TaskId: t2.Id)));

        var tc = await _ws.QualityService.CreateTestCaseAsync(p1.Id, new SaveTestCaseRequest("Unit Check", "Domain.Tests", TestCaseStatus.ToWrite, t1.Id));
        var tcUpdated = await _ws.QualityService.UpdateTestCaseStatusAsync(tc.Id, TestCaseStatus.Passing);
        Assert.Equal(TestCaseStatus.Passing, tcUpdated.Status);

        var issue1 = await _ws.QualityService.CreateIssueAsync(p1.Id, new SaveIssueEntryRequest(IssueSeverity.Critical, "Crash on save", "Stacktrace", "Runtime", t1.Id));
        var issue2 = await _ws.QualityService.CreateIssueAsync(p2.Id, new SaveIssueEntryRequest(IssueSeverity.Warning, "Archived warning"));

        // Cross-project filter excludes archived by default
        var activeIssues = await _ws.QualityService.GetIssuesAsync(new IssueFilterRequest(IncludeArchivedProjects: false));
        Assert.Single(activeIssues);
        Assert.Equal(issue1.Id, activeIssues[0].Id);

        var allIssues = await _ws.QualityService.GetIssuesAsync(new IssueFilterRequest(IncludeArchivedProjects: true));
        Assert.Equal(2, allIssues.Count);

        var resolved = await _ws.QualityService.ChangeIssueStatusAsync(issue1.Id, IssueStatus.Resolved);
        Assert.Equal(IssueStatus.Resolved, resolved.Status);
        Assert.NotNull(resolved.ResolvedAt);

        var reopened = await _ws.QualityService.ChangeIssueStatusAsync(issue1.Id, IssueStatus.Open);
        Assert.Null(reopened.ResolvedAt);

        // Deleting linked task sets TestCase.TaskId & IssueEntry.TaskId to null (SetNull)
        await _ws.TaskService.DeleteTaskAsync(t1.Id);
        var tcAfterTaskDelete = Assert.Single(await _ws.QualityService.GetTestCasesAsync(p1.Id));
        Assert.Null(tcAfterTaskDelete.TaskId);
        var issueAfterTaskDelete = Assert.Single(await _ws.QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: p1.Id)));
        Assert.Null(issueAfterTaskDelete.TaskId);

        await _ws.QualityService.DeleteTestCaseAsync(tc.Id);
        await _ws.QualityService.DeleteIssueAsync(issue1.Id);
        await _ws.QualityService.DeleteIssueAsync(issue2.Id);
    }

    [Fact]
    public async Task DbSeederIdempotencyDashboardSearchAndSettingsReset_WorkCleanly()
    {
        // Seed via ResetDemoDataAsync (which clears and calls DbSeeder.SeedAsync)
        await _ws.SettingsService.ResetDemoDataAsync();

        var summary1 = await _ws.SettingsService.GetSettingsSummaryAsync();
        Assert.True(summary1.ProjectCount >= 3);
        Assert.True(summary1.TaskCount >= 10);
        Assert.True(summary1.WorkflowCount >= 2);
        Assert.True(summary1.PeopleCount >= 5);
        Assert.True(summary1.ResourceCount >= 4);
        Assert.True(summary1.IssueCount >= 4);
        Assert.True(summary1.ChangeLogCount > 0);

        // Calling DbSeeder.SeedAsync a second time is strictly idempotent
        await using (var db = _ws.CreateDbContext())
        {
            await DbSeeder.SeedAsync(db, _ws.Time);
        }

        var summary2 = await _ws.SettingsService.GetSettingsSummaryAsync();
        Assert.Equal(summary1.ProjectCount, summary2.ProjectCount);
        Assert.Equal(summary1.TaskCount, summary2.TaskCount);
        Assert.Equal(summary1.WorkflowCount, summary2.WorkflowCount);

        var dashboard = await _ws.DashboardService.GetDashboardAsync();
        Assert.True(dashboard.ActiveProjectCount >= 1);
        Assert.True(dashboard.OverdueTaskCount >= 1);
        Assert.NotEmpty(dashboard.Projects);
        Assert.NotEmpty(dashboard.RecentActivity);

        var search = await _ws.DashboardService.SearchAsync("Elena");
        Assert.NotEmpty(search.People);

        var taskSearch = await _ws.DashboardService.SearchAsync("AuditInterceptor");
        Assert.NotEmpty(taskSearch.Tasks);

        // Reset again after mutating data -> restores clean demo counts
        await _ws.PeopleService.CreatePersonAsync(new SavePersonRequest("Temp Person"));
        await _ws.SettingsService.ResetDemoDataAsync();

        var summary3 = await _ws.SettingsService.GetSettingsSummaryAsync();
        Assert.Equal(summary1.PeopleCount, summary3.PeopleCount);
    }
}
