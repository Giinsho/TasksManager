using TasksManager.Application.DTOs;
using TasksManager.Application.Tests.Fixtures;
using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Tests;

public sealed class ProjectAndMetadataServiceTests : IAsyncLifetime
{
    private readonly TestWorkspace _ws = new();

    public Task InitializeAsync() => _ws.InitializeAsync();
    public Task DisposeAsync() => _ws.DisposeAsync();

    private async Task<WorkflowDetailDto> CreateStandardWorkflowAsync(string name = "Standard")
    {
        return await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            name,
            "Standard 3-stage flow",
            true,
            [
                new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Doing", StageCategory.InProgress, "#8b5cf6", 1, 2),
                new SaveWorkflowStageRequest(null, "Done", StageCategory.Done, "#a3e635", 2, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Todo", "Doing", "Start"),
                new SaveWorkflowTransitionRequest("Doing", "Done", "Finish")
            ]));
    }

    [Fact]
    public async Task ProjectCrud_NormalizesKeyAndEnforcesUniqueness()
    {
        var wf = await CreateStandardWorkflowAsync();

        var created = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest(
            "  Alpha Platform  ",
            "  alp1 ",
            wf.Id,
            "Platform rewrite",
            ProjectStatus.Active,
            new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            "#8b5cf6"));

        Assert.Equal("Alpha Platform", created.Name);
        Assert.Equal("ALP1", created.Key);
        Assert.Equal(ProjectStatus.Active, created.Status);

        // Duplicate key rejected (even with different casing/whitespace)
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Another", "alp1", wf.Id)));

        var updated = await _ws.ProjectService.UpdateProjectAsync(created.Id, new UpdateProjectRequest(
            "Alpha Core",
            "alp2",
            wf.Id,
            "Updated desc",
            ProjectStatus.OnHold,
            created.StartDate,
            created.DueDate,
            "#22d3ee"));

        Assert.Equal("Alpha Core", updated.Name);
        Assert.Equal("ALP2", updated.Key);
        Assert.Equal(ProjectStatus.OnHold, updated.Status);
        Assert.Equal("#22d3ee", updated.Color);
    }

    [Fact]
    public async Task UpdateProject_BlocksWorkflowChangeWhenProjectHasTasks_AllowsWhenEmpty()
    {
        var wf1 = await CreateStandardWorkflowAsync("WF1");
        var wf2 = await CreateStandardWorkflowAsync("WF2");

        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Proj", "PRJ", wf1.Id));

        // Allowed while project has zero tasks
        var switched = await _ws.ProjectService.UpdateProjectAsync(project.Id, new UpdateProjectRequest(
            project.Name, project.Key, wf2.Id, null, ProjectStatus.Active, null, null, project.Color));
        Assert.Equal(wf2.Id, switched.WorkflowId);

        // Add task -> workflow change now blocked
        await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest("Task 1"));
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ProjectService.UpdateProjectAsync(project.Id, new UpdateProjectRequest(
                project.Name, project.Key, wf1.Id, null, ProjectStatus.Active, null, null, project.Color)));
    }

    [Fact]
    public async Task ArchiveAndRestoreProject_RespectsFiltersAndRejectsArchivedRestoreStatus()
    {
        var wf = await CreateStandardWorkflowAsync();
        var p1 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("One", "ONE", wf.Id, Status: ProjectStatus.Active));
        var p2 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Two", "TWO", wf.Id, Status: ProjectStatus.Planning));

        await _ws.ProjectService.ArchiveProjectAsync(p2.Id);

        var activeList = await _ws.ProjectService.GetProjectsAsync(includeArchived: false);
        Assert.Single(activeList);
        Assert.Equal(p1.Id, activeList[0].Id);

        var allList = await _ws.ProjectService.GetProjectsAsync(includeArchived: true);
        Assert.Equal(2, allList.Count);

        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ProjectService.RestoreProjectAsync(p2.Id, ProjectStatus.Archived));

        await _ws.ProjectService.RestoreProjectAsync(p2.Id, ProjectStatus.Active);
        var restored = await _ws.ProjectService.GetProjectByIdAsync(p2.Id);
        Assert.NotNull(restored);
        Assert.Equal(ProjectStatus.Active, restored!.Status);
    }

    [Fact]
    public async Task DeleteProject_WithTaskDependencies_CleansUpDependenciesAndSucceeds()
    {
        var wf = await CreateStandardWorkflowAsync();
        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("DeleteMe", "DEL", wf.Id));
        var ms = await _ws.ProjectService.CreateMilestoneAsync(project.Id, new SaveMilestoneRequest("MS1"));
        var t1 = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest("Blocker", MilestoneId: ms.Id));
        var t2 = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest("Blocked", ParentTaskId: t1.Id, MilestoneId: ms.Id));
        await _ws.TaskService.AddDependencyAsync(t2.Id, t1.Id);
        await _ws.TaskService.LogTimeAsync(t1.Id, new LogTimeRequest(1m, _ws.Time.GetUtcNow().UtcDateTime));
        await _ws.TaskService.AddCommentAsync(t2.Id, new AddCommentRequest("Note"));
        await _ws.QualityService.CreateTestCaseAsync(project.Id, new SaveTestCaseRequest("TC", "Target", TestCaseStatus.Passing, t1.Id));
        await _ws.QualityService.CreateIssueAsync(project.Id, new SaveIssueEntryRequest(IssueSeverity.Warning, "Warn", TaskId: t2.Id));

        await _ws.ProjectService.DeleteProjectAsync(project.Id);

        Assert.Null(await _ws.ProjectService.GetProjectByIdAsync(project.Id));
        Assert.Null(await _ws.TaskService.GetTaskDetailAsync(t1.Id));
        Assert.Null(await _ws.TaskService.GetTaskDetailAsync(t2.Id));
    }

    [Fact]
    public async Task MilestonesNotesRepoLinksAndOverview_CrudAndStatsWork()
    {
        var wf = await CreateStandardWorkflowAsync();
        var doneStage = wf.Stages.Single(s => s.Category == StageCategory.Done);
        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Meta", "MET", wf.Id, Status: ProjectStatus.Active));

        var ms = await _ws.ProjectService.CreateMilestoneAsync(project.Id, new SaveMilestoneRequest("Release 1", "First drop", _ws.Time.GetUtcNow().UtcDateTime.AddDays(7)));
        var updatedMs = await _ws.ProjectService.UpdateMilestoneAsync(ms.Id, new SaveMilestoneRequest("Release 1.0", "Updated", ms.DueDate, true));
        Assert.Equal("Release 1.0", updatedMs.Name);
        Assert.True(updatedMs.IsCompleted);

        var note = await _ws.ProjectService.CreateNoteAsync(project.Id, new SaveProjectNoteRequest("Design Doc", "# Heading\nBody"));
        var updatedNote = await _ws.ProjectService.UpdateNoteAsync(note.Id, new SaveProjectNoteRequest("Design Doc v2", "Updated markdown"));
        Assert.Equal("Design Doc v2", updatedNote.Title);

        var repo = await _ws.ProjectService.CreateRepositoryLinkAsync(project.Id, new SaveRepositoryLinkRequest(
            "https://github.com/acme/meta", RepositoryProvider.GitHub, "main", "Primary repo"));
        var updatedRepo = await _ws.ProjectService.UpdateRepositoryLinkAsync(repo.Id, new SaveRepositoryLinkRequest(
            "https://gitlab.com/acme/meta", RepositoryProvider.GitLab, "develop", "Moved"));
        Assert.Equal(RepositoryProvider.GitLab, updatedRepo.Provider);

        var t1 = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest("Done Task", doneStage.Id, EstimateHours: 5m, MilestoneId: ms.Id));
        await _ws.TaskService.LogTimeAsync(t1.Id, new LogTimeRequest(3.25m, _ws.Time.GetUtcNow().UtcDateTime));

        var overview = await _ws.ProjectService.GetProjectOverviewAsync(project.Id);
        Assert.NotNull(overview);
        Assert.Equal(1, overview!.TotalTaskCount);
        Assert.Equal(1, overview.DoneCount);
        Assert.Equal(100, overview.ProgressPercent);
        Assert.Equal(5m, overview.TotalEstimatedHours);
        Assert.Equal(3.25m, overview.TotalLoggedHours);
        Assert.Single(overview.Milestones);

        await _ws.ProjectService.DeleteNoteAsync(note.Id);
        await _ws.ProjectService.DeleteRepositoryLinkAsync(repo.Id);
        await _ws.ProjectService.DeleteMilestoneAsync(ms.Id);

        Assert.Empty(await _ws.ProjectService.GetNotesAsync(project.Id));
        Assert.Empty(await _ws.ProjectService.GetRepositoryLinksAsync(project.Id));
        Assert.Empty(await _ws.ProjectService.GetMilestonesAsync(project.Id));
    }
}
