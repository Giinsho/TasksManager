using TasksManager.Application.DTOs;
using TasksManager.Application.Tests.Fixtures;
using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Tests;

public sealed class TaskServiceAndWorkflowRulesTests : IAsyncLifetime
{
    private readonly TestWorkspace _ws = new();

    public Task InitializeAsync() => _ws.InitializeAsync();
    public Task DisposeAsync() => _ws.DisposeAsync();

    private async Task<(WorkflowDetailDto Workflow, WorkflowStageDto Todo, WorkflowStageDto InProgress, WorkflowStageDto Done)> SetupWorkflowAsync(int? inProgressWip = 1)
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Delivery",
            null,
            true,
            [
                new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "In Progress", StageCategory.InProgress, "#8b5cf6", 1, inProgressWip),
                new SaveWorkflowStageRequest(null, "Done", StageCategory.Done, "#a3e635", 2, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Todo", "In Progress"),
                new SaveWorkflowTransitionRequest("In Progress", "Done"),
                new SaveWorkflowTransitionRequest("Done", "In Progress")
            ]));

        return (
            wf,
            wf.Stages.Single(s => s.Name == "Todo"),
            wf.Stages.Single(s => s.Name == "In Progress"),
            wf.Stages.Single(s => s.Name == "Done"));
    }

    [Fact]
    public async Task MoveStageAndUpdateTask_EnforceTransitionsWipLimitsAndCompletedAt()
    {
        var (wf, todo, inProgress, done) = await SetupWorkflowAsync(inProgressWip: 1);
        var p1 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Proj1", "P1", wf.Id, Status: ProjectStatus.Active));
        var p2 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Proj2", "P2", wf.Id, Status: ProjectStatus.Active));

        var t1 = await _ws.TaskService.CreateTaskAsync(p1.Id, new CreateTaskRequest("P1 Task 1"));
        var t2 = await _ws.TaskService.CreateTaskAsync(p1.Id, new CreateTaskRequest("P1 Task 2"));
        var p2Task = await _ws.TaskService.CreateTaskAsync(p2.Id, new CreateTaskRequest("P2 Task 1"));

        Assert.Equal(todo.Id, t1.StageId);

        // Disallowed direct Todo -> Done rejected via MoveStageAsync AND UpdateTaskAsync
        await Assert.ThrowsAsync<WorkflowTransitionException>(() =>
            _ws.TaskService.MoveStageAsync(t1.Id, new MoveTaskStageRequest(done.Id)));

        await Assert.ThrowsAsync<WorkflowTransitionException>(() =>
            _ws.TaskService.UpdateTaskAsync(t1.Id, new UpdateTaskRequest(
                t1.Title, t1.Description, done.Id, t1.Priority, t1.AssigneeId, t1.EstimateHours, t1.StartDate, t1.DueDate, t1.ParentTaskId, t1.MilestoneId, t1.Tags)));

        // Move t1 -> In Progress (fills P1 WIP limit of 1)
        var moved1 = await _ws.TaskService.MoveStageAsync(t1.Id, new MoveTaskStageRequest(inProgress.Id));
        Assert.Equal(inProgress.Id, moved1.StageId);
        Assert.Null(moved1.CompletedAt);

        // P1 WIP limit blocks t2 -> In Progress
        await Assert.ThrowsAsync<WipLimitExceededException>(() =>
            _ws.TaskService.MoveStageAsync(t2.Id, new MoveTaskStageRequest(inProgress.Id)));

        // Per-project WIP isolation: P2 sharing the same workflow can still move p2Task -> In Progress!
        var movedP2 = await _ws.TaskService.UpdateTaskAsync(p2Task.Id, new UpdateTaskRequest(
            p2Task.Title, p2Task.Description, inProgress.Id, p2Task.Priority, null, null, null, null, null, null, null));
        Assert.Equal(inProgress.Id, movedP2.StageId);

        // Entering Done sets CompletedAt; leaving Done clears CompletedAt
        var completed = await _ws.TaskService.MoveStageAsync(t1.Id, new MoveTaskStageRequest(done.Id));
        Assert.NotNull(completed.CompletedAt);

        var reopened = await _ws.TaskService.UpdateTaskAsync(t1.Id, new UpdateTaskRequest(
            completed.Title, completed.Description, inProgress.Id, completed.Priority, null, null, null, null, null, null, null));
        Assert.Null(reopened.CompletedAt);
    }

    [Fact]
    public async Task TaskDatesDurationAndOverdue_EnforceRangeAndTrackUtcTime()
    {
        var (wf, todo, _, done) = await SetupWorkflowAsync();
        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Dates", "DAT", wf.Id));

        var start = new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc);
        var due = new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc);

        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest(
                "Bad Dates", todo.Id, StartDate: due, DueDate: start)));

        var task = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest(
            "Valid Dates", todo.Id, StartDate: start, DueDate: due));

        Assert.Equal(TimeSpan.FromDays(3), task.Duration);
        Assert.False(task.IsOverdue); // Current time is 2026-11-15

        _ws.Time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 1, 0, 0, TimeSpan.Zero));
        var overdueDetail = await _ws.TaskService.GetTaskDetailAsync(task.Id);
        Assert.True(overdueDetail!.IsOverdue);

        // Move to Done via InProgress -> no longer overdue
        var inProg = wf.Stages.Single(s => s.Name == "In Progress");
        await _ws.TaskService.MoveStageAsync(task.Id, new MoveTaskStageRequest(inProg.Id));
        var doneDetail = await _ws.TaskService.MoveStageAsync(task.Id, new MoveTaskStageRequest(done.Id));
        Assert.False(doneDetail.IsOverdue);
    }

    [Fact]
    public async Task DependenciesAndParentCycles_RejectCyclesAndCleanUpOnTaskDelete()
    {
        var (wf, _, _, _) = await SetupWorkflowAsync(inProgressWip: 10);
        var p1 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Graph1", "GR1", wf.Id));
        var p2 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Graph2", "GR2", wf.Id));

        var a = await _ws.TaskService.CreateTaskAsync(p1.Id, new CreateTaskRequest("Task A"));
        var b = await _ws.TaskService.CreateTaskAsync(p1.Id, new CreateTaskRequest("Task B", ParentTaskId: a.Id));
        var c = await _ws.TaskService.CreateTaskAsync(p1.Id, new CreateTaskRequest("Task C", ParentTaskId: b.Id));
        var otherProjTask = await _ws.TaskService.CreateTaskAsync(p2.Id, new CreateTaskRequest("Other"));

        // Dependency cycle: A -> B -> C -> A
        await _ws.TaskService.AddDependencyAsync(a.Id, b.Id);
        await _ws.TaskService.AddDependencyAsync(b.Id, c.Id);

        await Assert.ThrowsAsync<DependencyCycleException>(() => _ws.TaskService.AddDependencyAsync(c.Id, a.Id));
        await Assert.ThrowsAsync<DependencyCycleException>(() => _ws.TaskService.AddDependencyAsync(a.Id, a.Id));
        await Assert.ThrowsAsync<DomainValidationException>(() => _ws.TaskService.AddDependencyAsync(a.Id, b.Id));
        await Assert.ThrowsAsync<DomainValidationException>(() => _ws.TaskService.AddDependencyAsync(a.Id, otherProjTask.Id));

        // Parent cycle: C is descendant of A, so setting A.ParentTaskId = C must throw DependencyCycleException
        await Assert.ThrowsAsync<DependencyCycleException>(() =>
            _ws.TaskService.UpdateTaskAsync(a.Id, new UpdateTaskRequest(
                a.Title, a.Description, a.StageId, a.Priority, null, null, null, null, c.Id, null, null)));

        // Cross-project parent rejected
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.TaskService.UpdateTaskAsync(a.Id, new UpdateTaskRequest(
                a.Title, a.Description, a.StageId, a.Priority, null, null, null, null, otherProjTask.Id, null, null)));

        // Delete B: removes inbound (A->B) & outbound (B->C) dependencies and clears C.ParentTaskId
        await _ws.TaskService.DeleteTaskAsync(b.Id);

        Assert.Null(await _ws.TaskService.GetTaskDetailAsync(b.Id));
        var cAfter = await _ws.TaskService.GetTaskDetailAsync(c.Id);
        Assert.NotNull(cAfter);
        Assert.Null(cAfter!.ParentTaskId);
        Assert.Empty(cAfter.Blockers);
        Assert.Empty(cAfter.Dependents);
    }

    [Fact]
    public async Task TimeEntriesCommentsBoardListAndTimeline_WorkEndToEnd()
    {
        var (wf, todo, inProgress, _) = await SetupWorkflowAsync(inProgressWip: 5);
        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Views", "VIW", wf.Id));
        var person = await _ws.PeopleService.CreatePersonAsync(new SavePersonRequest("Dev One", "dev1@test.local"));

        var t1 = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest(
            "Scheduled Alpha", todo.Id, TaskPriority.Critical, AssigneeId: person.Id, EstimateHours: 8m,
            StartDate: new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc),
            DueDate: new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc),
            Tags: "backend,api"));

        var t2 = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest(
            "Unscheduled Beta", inProgress.Id, TaskPriority.Low, Tags: "ui"));

        await _ws.TaskService.LogTimeAsync(t1.Id, new LogTimeRequest(2.50m, new DateTime(2026, 11, 12, 0, 0, 0, DateTimeKind.Utc), person.Id, "Initial work"));
        var te2 = await _ws.TaskService.LogTimeAsync(t1.Id, new LogTimeRequest(1.75m, new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc), person.Id, "Follow-up"));

        var comment = await _ws.TaskService.AddCommentAsync(t1.Id, new AddCommentRequest("First comment", person.Id));
        var edited = await _ws.TaskService.EditCommentAsync(comment.Id, "Edited comment");
        Assert.Equal("Edited comment", edited.Body);
        Assert.NotNull(edited.UpdatedAt);

        var detail = await _ws.TaskService.GetTaskDetailAsync(t1.Id);
        Assert.NotNull(detail);
        Assert.Equal(4.25m, detail!.LoggedHours);
        Assert.Single(detail.Comments);
        Assert.Single(detail.AllowedNextStages);
        Assert.Equal(inProgress.Id, detail.AllowedNextStages[0].Id);

        var board = await _ws.TaskService.GetBoardAsync(project.Id);
        Assert.NotNull(board);
        Assert.Equal(3, board!.Columns.Count);
        Assert.Equal(4.25m, board.Columns[0].Tasks[0].LoggedHours);

        var filtered = await _ws.TaskService.GetTaskListAsync(project.Id, new TaskFilterRequest(Priority: TaskPriority.Critical, Tag: "api"));
        Assert.Single(filtered);
        Assert.Equal(t1.Id, filtered[0].Id);

        var timeline = await _ws.TaskService.GetTimelineAsync(project.Id);
        Assert.NotNull(timeline);
        Assert.Single(timeline!.ScheduledTasks);
        Assert.Single(timeline.UnscheduledTasks);

        // Reorder & delete time entry / comment
        await _ws.TaskService.ReorderTasksAsync(project.Id, todo.Id, [t1.Id]);
        await _ws.TaskService.DeleteTimeEntryAsync(te2.Id);
        await _ws.TaskService.DeleteCommentAsync(comment.Id);

        var afterDelete = await _ws.TaskService.GetTaskDetailAsync(t1.Id);
        Assert.Equal(2.50m, afterDelete!.LoggedHours);
        Assert.Empty(afterDelete.Comments);
    }
}
