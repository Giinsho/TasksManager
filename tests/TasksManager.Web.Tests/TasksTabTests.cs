using Bunit;
using Microsoft.AspNetCore.Components;
using TasksManager.Application.DTOs;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;
using TasksManager.Web.Components.ProjectTabs;

namespace TasksManager.Web.Tests;

public class TasksTabTests : M4TestBase
{
    [Fact]
    public async Task TasksTab_Board_RendersOrderedColumnsCardsAndWipBadges()
    {
        var tmc = await GetProjectAsync("TMC");
        var workflow = await GetWorkflowByNameAsync("Software Delivery");
        var backlog = workflow.Stages.Single(s => s.Name == "Backlog");
        var toDo = workflow.Stages.Single(s => s.Name == "To Do");
        var inProgress = workflow.Stages.Single(s => s.Name == "In Progress");
        var review = workflow.Stages.Single(s => s.Name == "Review");
        var done = workflow.Stages.Single(s => s.Name == "Done");
        var t2 = await GetTaskByTitleAsync(tmc.Id, "Implement EF Core AuditInterceptor");
        var t3 = await GetTaskByTitleAsync(tmc.Id, "Build Kanban Drag-and-Drop Board");

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            var cols = cut.FindAll(".kanban-col");
            Assert.Equal(5, cols.Count);
            Assert.Equal(backlog.Id.ToString(), cols[0].GetAttribute("data-stage-id"));
            Assert.Equal(toDo.Id.ToString(), cols[1].GetAttribute("data-stage-id"));
            Assert.Equal(inProgress.Id.ToString(), cols[2].GetAttribute("data-stage-id"));
            Assert.Equal(review.Id.ToString(), cols[3].GetAttribute("data-stage-id"));
            Assert.Equal(done.Id.ToString(), cols[4].GetAttribute("data-stage-id"));

            Assert.Contains("3 / 6", cut.Find($"[data-testid='board-col-{toDo.Id}'] .wip-badge").TextContent);
            Assert.Contains("2 / 3", cut.Find($"[data-testid='board-col-{inProgress.Id}'] .wip-badge").TextContent);
            Assert.Contains("1 / 2", cut.Find($"[data-testid='board-col-{review.Id}'] .wip-badge").TextContent);

            var t2Card = cut.Find($"[data-testid='task-card-{t2.Id}']");
            Assert.Contains("overdue", t2Card.ClassList);

            var t3Card = cut.Find($"[data-testid='task-card-{t3.Id}']");
            Assert.Contains("0/2 sub", t3Card.TextContent);
            Assert.Contains("⛔ 1", t3Card.TextContent);
        });
    }

    [Fact]
    public async Task TasksTab_Board_DragAndDropValidMove_HitsAtWipLimitAndPersists()
    {
        var tmc = await GetProjectAsync("TMC");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var changedCount = 0;

        var cut = Render<TasksTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changedCount++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t5.Id}']")));

        DragAndDrop(
            cut.Find($"[data-testid='task-card-{t5.Id}']"),
            cut.Find($"[data-testid='board-col-{inProgress.Id}']"));

        await WaitForAssertionAsync(cut, () =>
        {
            var col = cut.Find($"[data-testid='board-col-{inProgress.Id}']");
            Assert.Contains("at-wip", col.ClassList);
            Assert.NotEmpty(col.QuerySelectorAll($"[data-testid='task-card-{t5.Id}']"));
            var badge = col.QuerySelector(".wip-badge")!;
            Assert.Contains("3 / 3", badge.TextContent);
            Assert.Contains("badge-tone-amber", badge.ClassList);
            Assert.True(changedCount >= 1);
        });

        var persisted = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Equal(inProgress.Id, persisted!.StageId);
    }

    [Fact]
    public async Task TasksTab_Board_DragIndicators_MarkValidInvalidAndActiveDropTargets()
    {
        var tmc = await GetProjectAsync("TMC");
        var toDo = await GetStageByNameAsync(tmc.WorkflowId, "To Do");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t7 = await GetTaskByTitleAsync(tmc.Id, "Docker Compose Production Hardening");

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t7.Id}']")));

        cut.Find($"[data-testid='task-card-{t7.Id}']").DragStart();
        Assert.Contains("drop-valid", cut.Find($"[data-testid='board-col-{toDo.Id}']").ClassList);
        Assert.Contains("drop-invalid", cut.Find($"[data-testid='board-col-{inProgress.Id}']").ClassList);

        cut.Find($"[data-testid='board-col-{toDo.Id}']").DragOver();
        Assert.Contains("drop-active", cut.Find($"[data-testid='board-col-{toDo.Id}']").ClassList);

        cut.Find($"[data-testid='board-col-{toDo.Id}']").DragLeave();
        Assert.DoesNotContain("drop-active", cut.Find($"[data-testid='board-col-{toDo.Id}']").ClassList);

        cut.Find($"[data-testid='task-card-{t7.Id}']").DragEnd();
        Assert.DoesNotContain("drop-valid", cut.Find($"[data-testid='board-col-{toDo.Id}']").ClassList);
        Assert.DoesNotContain("drop-active", cut.Find($"[data-testid='board-col-{toDo.Id}']").ClassList);
    }

    [Fact]
    public async Task TasksTab_Board_SameColumnDrop_IsNoOp()
    {
        var tmc = await GetProjectAsync("TMC");
        var backlog = await GetStageByNameAsync(tmc.WorkflowId, "Backlog");
        var t7 = await GetTaskByTitleAsync(tmc.Id, "Docker Compose Production Hardening");
        var changedCount = 0;

        var cut = Render<TasksTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changedCount++)));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t7.Id}']")));

        DragAndDrop(
            cut.Find($"[data-testid='task-card-{t7.Id}']"),
            cut.Find($"[data-testid='board-col-{backlog.Id}']"));

        Assert.Empty(cut.FindAll("[data-testid=board-error]"));
        Assert.Equal(0, changedCount);
        Assert.NotEmpty(cut.Find($"[data-testid='board-col-{backlog.Id}']").QuerySelectorAll($"[data-testid='task-card-{t7.Id}']"));
        Assert.Equal(backlog.Id, (await TaskService.GetTaskDetailAsync(t7.Id))!.StageId);
    }

    [Fact]
    public async Task TasksTab_NewTaskModal_CreatesTaskWithAllFieldsAndPersists()
    {
        var tmc = await GetProjectAsync("TMC");
        var toDo = await GetStageByNameAsync(tmc.WorkflowId, "To Do");
        var marcus = await GetPersonByNameAsync("Marcus Chen");
        var m2 = await GetMilestoneByNameAsync(tmc.Id, "M2 Core Workspace Beta");

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-task-btn]")));

        cut.Find("[data-testid=new-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Task")));

        cut.Find("#nt-title").Input("Verify Board Modal E2E");
        cut.Find("#nt-desc").Change("Created through modal form");
        cut.Find("#nt-stage").Change(toDo.Id.ToString());
        cut.Find("#nt-prio").Change(TaskPriority.High.ToString());
        cut.Find("#nt-assignee").Change(marcus.Id.ToString());
        cut.Find("#nt-ms").Change(m2.Id.ToString());
        cut.Find("#nt-start").Change("2026-12-01");
        cut.Find("#nt-due").Change("2026-12-10");
        cut.Find("#nt-est").Change("5");
        cut.Find("#nt-tags").Change("e2e, modal");

        cut.Find("[data-testid=create-task-submit]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("Verify Board Modal E2E", cut.Find($"[data-testid='board-col-{toDo.Id}']").TextContent);
        });

        var created = await GetTaskByTitleAsync(tmc.Id, "Verify Board Modal E2E");
        Assert.Equal(toDo.Id, created.StageId);
        Assert.Equal(TaskPriority.High, created.Priority);
        Assert.Equal(marcus.Id, created.AssigneeId);
        Assert.Equal(m2.Id, created.MilestoneId);
        Assert.Equal(5m, created.EstimateHours);
        Assert.Equal(new DateTime(2026, 12, 1), created.StartDate!.Value.Date);
        Assert.Equal(new DateTime(2026, 12, 10), created.DueDate!.Value.Date);
    }

    [Fact]
    public async Task TasksTab_NewTaskModal_ResetsFieldsWhenReopened()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-task-btn]")));

        cut.Find("[data-testid=new-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#nt-title")));

        cut.Find("#nt-title").Input("Transient Title");
        cut.Find("#nt-prio").Change(TaskPriority.Critical.ToString());
        FindDialog(cut, "New Task").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        cut.Find("[data-testid=new-task-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(string.Empty, cut.Find("#nt-title").GetAttribute("value") ?? string.Empty);
            Assert.Equal(TaskPriority.Medium.ToString(), cut.Find("#nt-prio").GetAttribute("value"));
        });
    }

    [Fact]
    public async Task TasksTab_NewTaskModal_BlankTitleAndInvalidDates_ShowValidationErrors()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-task-btn]")));

        cut.Find("[data-testid=new-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#nt-title")));

        cut.Find("#nt-title").Input("   ");
        cut.Find("[data-testid=create-task-submit]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Title is required.", cut.Find("[data-testid=new-task-error]").TextContent));

        cut.Find("#nt-title").Input("Invalid Range Task");
        cut.Find("#nt-start").Change("2026-12-20");
        cut.Find("#nt-due").Change("2026-12-10");
        cut.Find("[data-testid=create-task-submit]").Click();

        await WaitForAssertionAsync(cut, () =>
            Assert.False(string.IsNullOrWhiteSpace(cut.Find("[data-testid=new-task-error]").TextContent)));

        var allTasks = await TaskService.GetTaskListAsync(tmc.Id);
        Assert.DoesNotContain(allTasks, t => t.Title == "Invalid Range Task");
    }

    [Fact]
    public async Task TasksTab_Board_DragAndDropInvalidTransition_ShowsBoardErrorAndKeepsStage()
    {
        var tmc = await GetProjectAsync("TMC");
        var backlog = await GetStageByNameAsync(tmc.WorkflowId, "Backlog");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t7 = await GetTaskByTitleAsync(tmc.Id, "Docker Compose Production Hardening");

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t7.Id}']")));

        DragAndDrop(
            cut.Find($"[data-testid='task-card-{t7.Id}']"),
            cut.Find($"[data-testid='board-col-{inProgress.Id}']"));

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=board-error]");
            Assert.False(string.IsNullOrWhiteSpace(err.TextContent));
            Assert.NotEmpty(cut.Find($"[data-testid='board-col-{backlog.Id}']").QuerySelectorAll($"[data-testid='task-card-{t7.Id}']"));
        });

        var persisted = await TaskService.GetTaskDetailAsync(t7.Id);
        Assert.Equal(backlog.Id, persisted!.StageId);
    }

    [Fact]
    public async Task TasksTab_Board_DragAndDropExceedingWipLimit_ShowsBoardError()
    {
        var tmc = await GetProjectAsync("TMC");
        var toDo = await GetStageByNameAsync(tmc.WorkflowId, "To Do");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var t6 = await GetTaskByTitleAsync(tmc.Id, "Implement Timeline Gantt View");

        // Fill In Progress to 3/3 first
        await TaskService.MoveStageAsync(t5.Id, new MoveTaskStageRequest(inProgress.Id));

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t6.Id}']")));

        DragAndDrop(
            cut.Find($"[data-testid='task-card-{t6.Id}']"),
            cut.Find($"[data-testid='board-col-{inProgress.Id}']"));

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=board-error]");
            Assert.Contains("WIP", err.TextContent, StringComparison.OrdinalIgnoreCase);
            Assert.NotEmpty(cut.Find($"[data-testid='board-col-{toDo.Id}']").QuerySelectorAll($"[data-testid='task-card-{t6.Id}']"));
        });

        var persisted = await TaskService.GetTaskDetailAsync(t6.Id);
        Assert.Equal(toDo.Id, persisted!.StageId);
    }

    [Fact]
    public async Task TasksTab_Board_OverWipLimitColumn_RendersOverWipRedBadge()
    {
        var tmc = await GetProjectAsync("TMC");
        var review = await GetStageByNameAsync(tmc.WorkflowId, "Review");

        await using (var db = await DbFactory.CreateDbContextAsync())
        {
            var stage = (await db.WorkflowStages.FindAsync(review.Id))!;
            db.TaskItems.Add(new TaskItem(tmc.Id, "Over WIP Task A", stage, targetStageProjectTaskCount: 0, order: 10));
            db.TaskItems.Add(new TaskItem(tmc.Id, "Over WIP Task B", stage, targetStageProjectTaskCount: 0, order: 11));
            await db.SaveChangesAsync();
        }

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            var col = cut.Find($"[data-testid='board-col-{review.Id}']");
            Assert.Contains("over-wip", col.ClassList);
            var badge = col.QuerySelector(".wip-badge")!;
            Assert.Contains("3 / 2", badge.TextContent);
            Assert.Contains("badge-tone-red", badge.ClassList);
        });
    }

    [Fact]
    public async Task TasksTab_ListView_All6Filters_FilterRowsAccurately()
    {
        var tmc = await GetProjectAsync("TMC");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var priya = await GetPersonByNameAsync("Priya Nair");
        var m1 = await GetMilestoneByNameAsync(tmc.Id, "M1 Domain Foundation");

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=view-list-btn]")));

        cut.Find("[data-testid=view-list-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));

        // 1. Search (@oninput)
        cut.Find("[data-testid=tasks-search]").Input("AuditInterceptor");
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Single(rows);
            Assert.Contains("AuditInterceptor", rows[0].TextContent);
        });
        cut.Find("[data-testid=tasks-search]").Input(string.Empty);
        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));

        // 2. Stage filter
        cut.Find("[data-testid=filter-stage]").Change(inProgress.Id.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Equal(2, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));
        cut.Find("[data-testid=filter-stage]").Change(Guid.Empty.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));

        // 3. Priority filter
        cut.Find("[data-testid=filter-priority]").Change(TaskPriority.Critical.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Single(rows);
            Assert.Contains("AuditInterceptor", rows[0].TextContent);
        });
        cut.Find("[data-testid=filter-priority]").Change(string.Empty);
        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));

        // 4. Assignee filter
        cut.Find("[data-testid=filter-assignee]").Change(priya.Id.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Equal(3, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));
        cut.Find("[data-testid=filter-assignee]").Change(Guid.Empty.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));

        // 5. Milestone filter
        cut.Find("[data-testid=filter-milestone]").Change(m1.Id.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Single(rows);
            Assert.Contains("Design Domain Entity Model", rows[0].TextContent);
        });
        cut.Find("[data-testid=filter-milestone]").Change(Guid.Empty.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));

        // 6. Overdue only
        cut.Find("[data-testid=filter-overdue]").Change(true);
        await WaitForAssertionAsync(cut, () => Assert.Equal(2, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));
        cut.Find("[data-testid=filter-overdue]").Change(false);
        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));
    }

    [Fact]
    public async Task TasksTab_NewTaskModal_WipLimitExceededAndNegativeEstimate_ShowNewTaskError()
    {
        var tmc = await GetProjectAsync("TMC");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");

        // Fill In Progress to 3/3
        await TaskService.MoveStageAsync(t5.Id, new MoveTaskStageRequest(inProgress.Id));

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-task-btn]")));

        cut.Find("[data-testid=new-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Task")));

        cut.Find("#nt-title").Input("WIP Overflow Modal Task");
        cut.Find("#nt-stage").Change(inProgress.Id.ToString());
        cut.Find("[data-testid=create-task-submit]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=new-task-error]").TextContent;
            Assert.Contains("WIP", err, StringComparison.OrdinalIgnoreCase);
        });

        // Negative EstimateHours on default Backlog stage
        cut.Find("#nt-stage").Change(Guid.Empty.ToString());
        cut.Find("#nt-est").Change("-2");
        cut.Find("[data-testid=create-task-submit]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=new-task-error]").TextContent;
            Assert.Contains("Estimate", err, StringComparison.OrdinalIgnoreCase);
        });

        var allTasks = await TaskService.GetTaskListAsync(tmc.Id);
        Assert.DoesNotContain(allTasks, t => t.Title == "WIP Overflow Modal Task");
    }

    [Fact]
    public async Task TasksTab_ListView_All7SortableHeaders_SortCorrectlyIncludingStageOrder()
    {
        var tmc = await GetProjectAsync("TMC");
        await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest(
            "Unestimated Null Task",
            Priority: TaskPriority.Low,
            EstimateHours: null,
            DueDate: null));

        var cut = Render<TasksTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.InitialView, "list"));

        await WaitForAssertionAsync(cut, () => Assert.Equal(10, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));

        // 1. Sort by Stage -> numeric StageOrder: Backlog(0) first, Done(4) last; desc: Done first, Backlog last
        cut.Find("[data-testid=sort-stage]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▲", cut.Find("[data-testid=sort-stage]").TextContent);
            Assert.Contains("Backlog", rows[0].TextContent);
            Assert.Contains("Done", rows[^1].TextContent);
        });
        cut.Find("[data-testid=sort-stage]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▼", cut.Find("[data-testid=sort-stage]").TextContent);
            Assert.Contains("Done", rows[0].TextContent);
            Assert.Contains("Backlog", rows[^1].TextContent);
        });

        // 2. Sort by Title asc & desc
        cut.Find("[data-testid=sort-title]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▲", cut.Find("[data-testid=sort-title]").TextContent);
            Assert.Contains("Add Global Search Indexing Polish", rows[0].TextContent);
            Assert.Contains("Write Workflow JSON Round-Trip Tests", rows[^1].TextContent);
        });
        cut.Find("[data-testid=sort-title]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▼", cut.Find("[data-testid=sort-title]").TextContent);
            Assert.Contains("Write Workflow JSON Round-Trip Tests", rows[0].TextContent);
            Assert.Contains("Add Global Search Indexing Polish", rows[^1].TextContent);
        });

        // 3. Sort by Priority asc (Low..Critical) & desc (Critical..Low)
        cut.Find("[data-testid=sort-priority]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▲", cut.Find("[data-testid=sort-priority]").TextContent);
            Assert.Contains("Low", rows[0].QuerySelectorAll("td")[3].TextContent);
            Assert.Contains("Implement EF Core AuditInterceptor", rows[^1].TextContent);
            Assert.Contains("Critical", rows[^1].QuerySelectorAll("td")[3].TextContent);
        });
        cut.Find("[data-testid=sort-priority]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▼", cut.Find("[data-testid=sort-priority]").TextContent);
            Assert.Contains("Implement EF Core AuditInterceptor", rows[0].TextContent);
            Assert.Contains("Critical", rows[0].QuerySelectorAll("td")[3].TextContent);
            Assert.Contains("Low", rows[^1].QuerySelectorAll("td")[3].TextContent);
        });

        // 4. Sort by DueDate asc & desc -> nulls ("—") always sort at the end
        cut.Find("[data-testid=sort-duedate]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▲", cut.Find("[data-testid=sort-duedate]").TextContent);
            Assert.Contains("Design Domain Entity Model", rows[0].TextContent);
            Assert.Equal("—", rows[^2].QuerySelectorAll("td")[5].TextContent.Trim());
            Assert.Equal("—", rows[^1].QuerySelectorAll("td")[5].TextContent.Trim());
        });
        cut.Find("[data-testid=sort-duedate]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▼", cut.Find("[data-testid=sort-duedate]").TextContent);
            Assert.Contains("Implement Timeline Gantt View", rows[0].TextContent);
            Assert.Equal("—", rows[^2].QuerySelectorAll("td")[5].TextContent.Trim());
            Assert.Equal("—", rows[^1].QuerySelectorAll("td")[5].TextContent.Trim());
        });

        // 5. Sort by EstimateHours asc & desc -> null ("—") always sorts at the end
        cut.Find("[data-testid=sort-estimatehours]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▲", cut.Find("[data-testid=sort-estimatehours]").TextContent);
            Assert.Equal("3h", rows[0].QuerySelectorAll("td")[6].TextContent.Trim());
            Assert.Contains("Build Kanban Drag-and-Drop Board", rows[^2].TextContent);
            Assert.Equal("16h", rows[^2].QuerySelectorAll("td")[6].TextContent.Trim());
            Assert.Contains("Unestimated Null Task", rows[^1].TextContent);
            Assert.Equal("—", rows[^1].QuerySelectorAll("td")[6].TextContent.Trim());
        });
        cut.Find("[data-testid=sort-estimatehours]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▼", cut.Find("[data-testid=sort-estimatehours]").TextContent);
            Assert.Contains("Build Kanban Drag-and-Drop Board", rows[0].TextContent);
            Assert.Equal("16h", rows[0].QuerySelectorAll("td")[6].TextContent.Trim());
            Assert.Contains("Unestimated Null Task", rows[^1].TextContent);
            Assert.Equal("—", rows[^1].QuerySelectorAll("td")[6].TextContent.Trim());
        });

        // 6. Sort by LoggedHours asc & desc
        cut.Find("[data-testid=sort-loggedhours]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▲", cut.Find("[data-testid=sort-loggedhours]").TextContent);
            Assert.Equal("0h", rows[0].QuerySelectorAll("td")[7].TextContent.Trim());
            Assert.Contains("Design Domain Entity Model", rows[^1].TextContent);
            Assert.Equal("11.5h", rows[^1].QuerySelectorAll("td")[7].TextContent.Trim());
        });
        cut.Find("[data-testid=sort-loggedhours]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▼", cut.Find("[data-testid=sort-loggedhours]").TextContent);
            Assert.Contains("Design Domain Entity Model", rows[0].TextContent);
            Assert.Equal("11.5h", rows[0].QuerySelectorAll("td")[7].TextContent.Trim());
            Assert.Contains("Implement EF Core AuditInterceptor", rows[1].TextContent);
            Assert.Equal("6.5h", rows[1].QuerySelectorAll("td")[7].TextContent.Trim());
            Assert.Equal("0h", rows[^1].QuerySelectorAll("td")[7].TextContent.Trim());
        });

        // 7. Sort by Order asc & desc (StageOrder, Order)
        cut.Find("[data-testid=sort-order]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▲", cut.Find("[data-testid=sort-order]").TextContent);
            Assert.Contains("Docker Compose Production Hardening", rows[0].TextContent);
            Assert.Contains("Design Domain Entity Model", rows[^1].TextContent);
        });
        cut.Find("[data-testid=sort-order]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid=tasks-list-table] tbody tr");
            Assert.Contains("▼", cut.Find("[data-testid=sort-order]").TextContent);
            Assert.Contains("Design Domain Entity Model", rows[0].TextContent);
            Assert.Contains("Docker Compose Production Hardening", rows[^1].TextContent);
        });
    }

    [Fact]
    public async Task TasksTab_ListView_NoMatchingFilter_ShowsEmptyState()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<TasksTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.InitialView, "list"));

        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));

        cut.Find("[data-testid=tasks-search]").Input("definitely-no-task-matches-this");

        await WaitForAssertionAsync(cut, () =>
        {
            var empty = cut.Find("[data-testid=empty-state]");
            Assert.Contains("No tasks", empty.TextContent);
        });
    }

    [Fact]
    public async Task TasksTab_RefreshTokenIncrement_ReloadsListView()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<TasksTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.InitialView, "list")
            .Add(x => x.RefreshToken, 0));

        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count));

        await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest("List Refresh Token Task"));

        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.InitialView, "list")
            .Add(x => x.RefreshToken, 1));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(10, cut.FindAll("[data-testid=tasks-list-table] tbody tr").Count);
            Assert.Contains("List Refresh Token Task", cut.Markup);
        });
    }

    [Fact]
    public async Task TasksTab_BoardView_All6Filters_IncludeTagSearchAndStageHiding()
    {
        var tmc = await GetProjectAsync("TMC");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var priya = await GetPersonByNameAsync("Priya Nair");
        var m1 = await GetMilestoneByNameAsync(tmc.Id, "M1 Domain Foundation");

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll(".task-card").Count));

        // 1. Tag search ("a11y" only in Tags of t8, not in Title)
        cut.Find("[data-testid=tasks-search]").Input("a11y");
        await WaitForAssertionAsync(cut, () =>
        {
            var cards = cut.FindAll(".task-card");
            Assert.Single(cards);
            Assert.Contains("Keyboard Accessibility for Cards", cards[0].TextContent);
        });
        cut.Find("[data-testid=tasks-search]").Input(string.Empty);
        await WaitForAssertionAsync(cut, () => Assert.Equal(9, cut.FindAll(".task-card").Count));

        // 2. Stage filter hides other columns on Board
        cut.Find("[data-testid=filter-stage]").Change(inProgress.Id.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            var cols = cut.FindAll(".kanban-col");
            Assert.Single(cols);
            Assert.Equal(inProgress.Id.ToString(), cols[0].GetAttribute("data-stage-id"));
            Assert.Equal(2, cut.FindAll(".task-card").Count);
        });
        cut.Find("[data-testid=filter-stage]").Change(Guid.Empty.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Equal(5, cut.FindAll(".kanban-col").Count));

        // 3. Priority filter
        cut.Find("[data-testid=filter-priority]").Change(TaskPriority.Critical.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            var cards = cut.FindAll(".task-card");
            Assert.Single(cards);
            Assert.Contains("AuditInterceptor", cards[0].TextContent);
        });
        cut.Find("[data-testid=filter-priority]").Change(string.Empty);

        // 4. Assignee filter
        cut.Find("[data-testid=filter-assignee]").Change(priya.Id.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Equal(3, cut.FindAll(".task-card").Count));
        cut.Find("[data-testid=filter-assignee]").Change(Guid.Empty.ToString());

        // 5. Milestone filter
        cut.Find("[data-testid=filter-milestone]").Change(m1.Id.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            var cards = cut.FindAll(".task-card");
            Assert.Single(cards);
            Assert.Contains("Design Domain Entity Model", cards[0].TextContent);
        });
        cut.Find("[data-testid=filter-milestone]").Change(Guid.Empty.ToString());

        // 6. Overdue only
        cut.Find("[data-testid=filter-overdue]").Change(true);
        await WaitForAssertionAsync(cut, () => Assert.Equal(2, cut.FindAll(".task-card").Count));
    }

    [Fact]
    public async Task TasksTab_ListView_RowClick_OpensTaskDrawer()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var cut = Render<TasksTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.InitialView, "list"));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-row-{t5.Id}']")));

        cut.Find($"[data-testid='task-row-{t5.Id}']").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]"));
            Assert.Equal("Write Workflow JSON Round-Trip Tests", cut.Find(".modal-title").TextContent.Trim());
        });
    }

    [Fact]
    public void ProjectStyles_AndThemeTokens_Enforce120msTransitionsPaletteRadiusAndNoCardHoverTransform()
    {
        var cut = Render<ProjectStyles>();
        var css = cut.Markup;

        Assert.Contains("120ms ease", css);
        Assert.Contains("--muted", css);
        Assert.Contains("--raised", css);
        Assert.Contains("--accent-red", css);
        Assert.Contains("--radius", css);

        var taskCardHoverLine = css.Split('\n').Single(l => l.Contains(".task-card:hover", StringComparison.Ordinal));
        Assert.DoesNotContain("transform", taskCardHoverLine, StringComparison.OrdinalIgnoreCase);

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? themePath = null;
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "TasksManager.Web", "wwwroot", "css", "theme.css");
            if (File.Exists(candidate))
            {
                themePath = candidate;
                break;
            }
            dir = dir.Parent;
        }
        Assert.NotNull(themePath);
        var themeCss = File.ReadAllText(themePath!);
        Assert.Contains("--muted: #9aa0ab;", themeCss);
        Assert.Contains("--raised: #272a31;", themeCss);
        Assert.Contains("--accent-red: #f87171;", themeCss);
        Assert.Contains("--radius: 8px;", themeCss);
    }
}
