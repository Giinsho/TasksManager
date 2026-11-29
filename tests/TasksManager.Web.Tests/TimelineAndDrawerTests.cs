using Bunit;
using Microsoft.AspNetCore.Components;
using TasksManager.Application.DTOs;
using TasksManager.Domain.Enums;
using TasksManager.Web.Components.ProjectTabs;

namespace TasksManager.Web.Tests;

public class TimelineAndDrawerTests : M4TestBase
{
    [Fact]
    public async Task TimelineTab_RendersScheduledBarsTodayLineMilestonesAndUnscheduledBucket()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<TimelineTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll(".gantt"));
            Assert.Equal(7, cut.FindAll(".gantt-bar").Count);
            Assert.Equal(2, cut.FindAll(".gantt-bar.overdue").Count);
            Assert.Single(cut.FindAll(".gantt-today"));
            Assert.Equal(2, cut.FindAll(".gantt-milestone").Count);
            Assert.Contains("Unscheduled (2)", cut.Markup);
            Assert.Contains("Docker Compose Production Hardening", cut.Markup);
            Assert.Contains("Add Global Search Indexing Polish", cut.Markup);
        });
    }

    [Fact]
    public async Task TimelineTab_ClickGanttBar_OpensTaskDrawer()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<TimelineTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll(".gantt-bar")));

        cut.FindAll(".gantt-bar")[0].Click();

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));
    }

    [Fact]
    public async Task TimelineTab_UnassignedScheduledTask_DisplaysTitleOnBar()
    {
        var tmc = await GetProjectAsync("TMC");
        var now = DateTime.UtcNow.Date;
        await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest(
            "Unassigned Gantt Bar Task",
            StartDate: now.AddDays(1),
            DueDate: now.AddDays(6)));

        var cut = Render<TimelineTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            var bars = cut.FindAll(".gantt-bar");
            Assert.Contains(bars, b => b.TextContent.Contains("Unassigned Gantt Bar Task"));
        });
    }

    [Fact]
    public async Task TimelineTab_RefreshTokenIncrement_ReloadsScheduledTasks()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<TimelineTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 0));

        await WaitForAssertionAsync(cut, () => Assert.Equal(7, cut.FindAll(".gantt-bar").Count));

        var now = DateTime.UtcNow.Date;
        await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest(
            "Refreshed Timeline Task",
            StartDate: now,
            DueDate: now.AddDays(4)));

        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 1));

        await WaitForAssertionAsync(cut, () => Assert.Equal(8, cut.FindAll(".gantt-bar").Count));
    }

    [Fact]
    public async Task TimelineTab_EmptyProject_ShowsNothingScheduledEmptyState()
    {
        var wf = await GetWorkflowByNameAsync("Software Delivery");
        var emptyProj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Empty Timeline", "ETL", wf.Id));

        var cut = Render<TimelineTab>(p => p.Add(x => x.ProjectId, emptyProj.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll(".gantt"));
            var empty = cut.Find("[data-testid=empty-state]");
            Assert.Contains("Nothing scheduled", empty.TextContent);
        });
    }

    [Fact]
    public async Task TimelineTab_EmptyTasksWithDatedMilestone_RendersGanttMilestoneAxis()
    {
        var wf = await GetWorkflowByNameAsync("Software Delivery");
        var proj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Milestone Only", "MOL", wf.Id));
        await ProjectService.CreateMilestoneAsync(proj.Id, new SaveMilestoneRequest("Launch Gate", DueDate: DateTime.UtcNow.Date.AddDays(10)));

        var cut = Render<TimelineTab>(p => p.Add(x => x.ProjectId, proj.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll(".gantt"));
            Assert.Single(cut.FindAll(".gantt-milestone"));
            Assert.Contains("Launch Gate", cut.Markup);
        });
    }

    [Fact]
    public async Task TimelineTab_ClickGanttLabelAndUnscheduledRow_OpenTaskDrawerAndPropagateOnChanged()
    {
        var tmc = await GetProjectAsync("TMC");
        var changedCount = 0;
        var cut = Render<TimelineTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changedCount++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll(".gantt-label")));

        // 1. Click scheduled .gantt-label -> opens TaskDrawer, edit & save fires TimelineTab.OnChanged
        var firstScheduledLabel = cut.FindAll(".gantt-label").First(l => !l.TextContent.TrimStart().StartsWith("◆", StringComparison.Ordinal));
        var expectedTitle = firstScheduledLabel.TextContent.Trim();
        firstScheduledLabel.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]"));
            Assert.Equal(expectedTitle, cut.Find(".modal-title").TextContent.Trim());
        });

        cut.Find("#td-title").Input(expectedTitle + " [Timeline]");
        cut.Find("[data-testid=save-task-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.True(changedCount >= 1);
            Assert.Contains(expectedTitle + " [Timeline]", cut.Markup);
        });

        cut.Find("[data-testid=modal-close]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=task-drawer]")));

        // 2. Click unscheduled task row -> opens TaskDrawer
        var unscheduledRow = cut.FindAll(".card-raised").First(r => r.TextContent.Contains("Docker Compose Production Hardening"));
        unscheduledRow.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]"));
            Assert.Equal("Docker Compose Production Hardening", cut.Find(".modal-title").TextContent.Trim());
        });
    }

    [Fact]
    public async Task TimelineTab_TodayOutsideAxisBounds_OmitsTodayLine()
    {
        var leg = await GetProjectAsync("LEG");
        var cut = Render<TimelineTab>(p => p.Add(x => x.ProjectId, leg.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll(".gantt"));
            Assert.Single(cut.FindAll(".gantt-bar"));
            Assert.Empty(cut.FindAll(".gantt-today"));
        });
    }

    [Fact]
    public async Task TaskDrawer_EditAndSaveDetails_UpdatesDomAndPersistsToSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var changedCount = 0;

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changedCount++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));

        cut.Find("#td-title").Input("Write Workflow JSON Round-Trip Tests Updated");
        cut.Find("#td-desc").Change("Expanded round-trip coverage");
        cut.Find("#td-prio").Change(TaskPriority.High.ToString());
        cut.Find("#td-est").Change("9");
        cut.Find("#td-tags").Change("testing,workflows,json");

        cut.Find("[data-testid=save-task-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.True(changedCount >= 1);
            Assert.Contains("Write Workflow JSON Round-Trip Tests Updated", cut.Find(".modal-title").TextContent);
        });

        var persisted = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Equal("Write Workflow JSON Round-Trip Tests Updated", persisted!.Title);
        Assert.Equal("Expanded round-trip coverage", persisted.Description);
        Assert.Equal(TaskPriority.High, persisted.Priority);
        Assert.Equal(9m, persisted.EstimateHours);
        Assert.Equal("testing,workflows,json", persisted.Tags);
    }

    [Fact]
    public async Task TaskDrawer_MoveStageButton_MovesTaskAndPersists()
    {
        var tmc = await GetProjectAsync("TMC");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));

        var startWorkBtn = cut.FindAll("button").Single(b => b.TextContent.Trim() == "Start Work");
        startWorkBtn.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("In Progress", cut.Find(".modal-subtitle").TextContent);
        });

        var persisted = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Equal(inProgress.Id, persisted!.StageId);
    }

    [Fact]
    public async Task TaskDrawer_AddAndNavigateSubtask_AndReturnViaParentLink()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-subtask-input]")));

        cut.Find("[data-testid=new-subtask-input]").Input("Verify schema version 2");
        cut.Find("[data-testid=add-subtask-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var subtasks = cut.FindAll("[data-testid=subtask-item]");
            Assert.Single(subtasks);
            Assert.Contains("Verify schema version 2", subtasks[0].TextContent);
        });

        cut.Find("[data-testid=subtask-item]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal("Verify schema version 2", cut.Find(".modal-title").TextContent.Trim());
            Assert.Contains("Write Workflow JSON Round-Trip Tests", cut.Find("[data-testid=parent-task-link]").TextContent);
        });

        cut.Find("[data-testid=parent-task-link]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal("Write Workflow JSON Round-Trip Tests", cut.Find(".modal-title").TextContent.Trim());
        });
    }

    [Fact]
    public async Task TaskDrawer_AddAndRemoveBlocker_UpdatesDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var t1 = await GetTaskByTitleAsync(tmc.Id, "Design Domain Entity Model");

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=blocker-select]")));

        cut.Find("[data-testid=blocker-select]").Change(t1.Id.ToString());
        cut.Find("[data-testid=add-blocker-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("[data-testid^='blocker-row-']");
            Assert.Single(rows);
            Assert.Contains("Design Domain Entity Model", rows[0].TextContent);
        });

        var afterAdd = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Single(afterAdd!.Blockers);

        cut.Find("[data-testid=remove-blocker-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid^='blocker-row-']"));
        });

        var afterRemove = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Empty(afterRemove!.Blockers);
    }

    [Fact]
    public async Task TaskDrawer_LogAndDeleteTimeEntry_UpdatesLoggedHoursAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var lucas = await GetPersonByNameAsync("Lucas Meyer");

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=time-hours-input]")));

        cut.Find("[data-testid=time-hours-input]").Change("2.5");
        cut.Find("[data-testid=time-person-select]").Change(lucas.Id.ToString());
        cut.Find("[data-testid=time-date-input]").Change("2026-11-28");
        cut.Find("[data-testid=time-note-input]").Change("Round-trip test cases");
        cut.Find("[data-testid=log-time-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Time (2.5h logged)", cut.Markup);
            var rows = cut.FindAll("[data-testid^='time-entry-']");
            Assert.Single(rows);
            Assert.Contains("Lucas Meyer", rows[0].TextContent);
        });

        var afterLog = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Equal(2.5m, afterLog!.LoggedHours);
        Assert.Single(afterLog.TimeEntries);
        Assert.Equal(lucas.Id, afterLog.TimeEntries[0].PersonId);
        Assert.Equal(new DateTime(2026, 11, 28), afterLog.TimeEntries[0].LoggedDate.Date);
        Assert.Equal("Round-trip test cases", afterLog.TimeEntries[0].Description);

        cut.Find("[data-testid=delete-time-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Time (0h logged)", cut.Markup);
            Assert.Empty(cut.FindAll("[data-testid^='time-entry-']"));
        });

        var afterDelete = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Equal(0m, afterDelete!.LoggedHours);
    }

    [Fact]
    public async Task TaskDrawer_AddEditAndDeleteComment_UpdatesDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var elena = await GetPersonByNameAsync("Elena Vance");

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=comment-input]")));

        cut.Find("[data-testid=comment-author-select]").Change(elena.Id.ToString());
        cut.Find("[data-testid=comment-input]").Input("Initial review comment");
        cut.Find("[data-testid=add-comment-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(2, cut.FindAll("[data-testid^='comment-row-']").Count);
            Assert.Contains("Initial review comment", cut.Markup);
            Assert.Contains("Elena Vance", cut.FindAll("[data-testid^='comment-row-']")[^1].TextContent);
        });

        var editButtons = cut.FindAll("[data-testid=edit-comment-btn]");
        editButtons[^1].Click();

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=edit-comment-input]")));
        cut.Find("[data-testid=edit-comment-input]").Input("Edited review comment");
        cut.Find("[data-testid=save-comment-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Edited review comment", cut.Markup);
            Assert.Contains("(edited)", cut.Markup);
        });

        var detailAfterEdit = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Contains(detailAfterEdit!.Comments, c =>
            c.Body == "Edited review comment"
            && c.UpdatedAt.HasValue
            && c.AuthorId == elena.Id
            && c.AuthorName == "Elena Vance");

        cut.FindAll("[data-testid=delete-comment-btn]")[^1].Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Single(cut.FindAll("[data-testid^='comment-row-']"));
            Assert.DoesNotContain("Edited review comment", cut.Markup);
        });

        var detailAfterDelete = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Single(detailAfterDelete!.Comments);
        Assert.DoesNotContain(detailAfterDelete.Comments, c => c.Body == "Edited review comment");
    }

    [Fact]
    public async Task TaskDrawer_DeleteTask_RequiresConfirmDialogAndDeletesFromSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var created = await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest("Disposable Drawer Task"));
        var isOpen = true;
        var changed = 0;

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, created.Id)
            .Add(x => x.IsOpen, isOpen)
            .Add(x => x.IsOpenChanged, EventCallback.Factory.Create<bool>(this, v => isOpen = v))
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=delete-task-btn]")));

        cut.Find("[data-testid=delete-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Task")));

        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.False(isOpen);
            Assert.True(changed >= 1);
        });

        Assert.Null(await TaskService.GetTaskDetailAsync(created.Id));
    }

    [Fact]
    public async Task TaskDrawer_DepartedAssignee_t12_HannahBrooksInactivePreservedOnOpenAndSave()
    {
        var tmc = await GetProjectAsync("TMC");
        var hannah = await GetPersonByNameAsync("Hannah Brooks");
        var t12 = await GetTaskByTitleAsync(tmc.Id, "Add Global Search Indexing Polish");
        Assert.Equal(hannah.Id, t12.AssigneeId);

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t12.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () =>
        {
            var assigneeSelect = cut.Find("#td-assignee");
            Assert.Contains("Hannah Brooks (inactive)", assigneeSelect.TextContent);
            Assert.Equal(hannah.Id.ToString(), assigneeSelect.GetAttribute("value"));
        });

        cut.Find("#td-title").Input("Add Global Search Indexing Polish v2");
        cut.Find("[data-testid=save-task-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal("Add Global Search Indexing Polish v2", cut.Find(".modal-title").TextContent.Trim());
        });

        var persisted = await TaskService.GetTaskDetailAsync(t12.Id);
        Assert.Equal(hannah.Id, persisted!.AssigneeId);
    }

    [Fact]
    public async Task TaskDrawer_DependencyCycleException_RendersInDrawerError()
    {
        var tmc = await GetProjectAsync("TMC");
        var t1 = await GetTaskByTitleAsync(tmc.Id, "Design Domain Entity Model");
        var t6 = await GetTaskByTitleAsync(tmc.Id, "Implement Timeline Gantt View");

        // Seeded chain: t6 depends on t3, t3 depends on t1. Making t1 depend on t6 creates a cycle.
        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t1.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=blocker-select]")));

        cut.Find("[data-testid=blocker-select]").Change(t6.Id.ToString());
        cut.Find("[data-testid=add-blocker-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=blocker-error]");
            Assert.Contains("cycle", err.TextContent, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(cut.FindAll("[data-testid=drawer-error]"));
        });

        var persisted = await TaskService.GetTaskDetailAsync(t1.Id);
        Assert.Empty(persisted!.Blockers);
    }

    [Fact]
    public async Task TaskDrawer_PreRunAsyncValidationErrors_PreserveUnsavedDetailsEdits()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#td-title")));

        cut.Find("#td-title").Input("Unsaved Edited Title");
        cut.Find("#td-desc").Change("Unsaved Edited Description");

        cut.Find("[data-testid=add-subtask-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Subtask title is required.", cut.Find("[data-testid=subtask-error]").TextContent));

        cut.Find("[data-testid=add-blocker-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Select a blocker task.", cut.Find("[data-testid=blocker-error]").TextContent));

        cut.Find("[data-testid=time-hours-input]").Change("0");
        cut.Find("[data-testid=log-time-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Hours must be greater than zero.", cut.Find("[data-testid=time-error]").TextContent));

        cut.Find("[data-testid=add-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Comment cannot be empty.", cut.Find("[data-testid=comment-error]").TextContent));

        Assert.Equal("Unsaved Edited Title", cut.Find("#td-title").GetAttribute("value"));
        Assert.Equal("Unsaved Edited Description", cut.Find("#td-desc").GetAttribute("value"));
    }

    [Fact]
    public async Task TaskDrawer_ValidSubAction_PreservesUnsavedDetailsEdits()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#td-title")));

        cut.Find("#td-title").Input("Unsaved Title During Comment");
        cut.Find("[data-testid=comment-input]").Input("Non-destructive comment");
        cut.Find("[data-testid=add-comment-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Non-destructive comment", cut.Markup);
            Assert.Equal("Unsaved Title During Comment", cut.Find("#td-title").GetAttribute("value"));
        });
    }

    [Fact]
    public async Task TaskDrawer_MoveStageBlockedByWipLimit_ShowsDrawerError()
    {
        var tmc = await GetProjectAsync("TMC");
        var toDo = await GetStageByNameAsync(tmc.WorkflowId, "To Do");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var t6 = await GetTaskByTitleAsync(tmc.Id, "Implement Timeline Gantt View");

        await TaskService.MoveStageAsync(t5.Id, new MoveTaskStageRequest(inProgress.Id));

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t6.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Start Work").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("WIP", cut.Find("[data-testid=drawer-error]").TextContent, StringComparison.OrdinalIgnoreCase);
        });

        var persisted = await TaskService.GetTaskDetailAsync(t6.Id);
        Assert.Equal(toDo.Id, persisted!.StageId);
    }

    [Fact]
    public async Task TaskDrawer_SaveDetailsValidation_BlankTitleInvalidDatesAndNegativeEstimate_ShowDrawerError()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#td-title")));

        // Blank title
        cut.Find("#td-title").Input("   ");
        cut.Find("[data-testid=save-task-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Task title is required.", cut.Find("[data-testid=drawer-error]").TextContent));

        // DueDate < StartDate
        cut.Find("#td-title").Input("Write Workflow JSON Round-Trip Tests");
        cut.Find("#td-start").Change("2026-12-20");
        cut.Find("#td-due").Change("2026-12-01");
        cut.Find("[data-testid=save-task-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("DueDate", cut.Find("[data-testid=drawer-error]").TextContent, StringComparison.OrdinalIgnoreCase));

        // Negative EstimateHours
        cut.Find("#td-start").Change("2026-12-01");
        cut.Find("#td-due").Change("2026-12-20");
        cut.Find("#td-est").Change("-3");
        cut.Find("[data-testid=save-task-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Estimate", cut.Find("[data-testid=drawer-error]").TextContent, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task TaskDrawer_CommentEditEdgeCases_BlankValidationCancelAndDeleteWhileEditing()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));

        await WaitForAssertionAsync(cut, () => Assert.Single(cut.FindAll("[data-testid=edit-comment-btn]")));

        // Blank edit-comment validation
        cut.Find("[data-testid=edit-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=edit-comment-input]")));
        cut.Find("[data-testid=edit-comment-input]").Input("   ");
        cut.Find("[data-testid=save-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Comment cannot be empty.", cut.Find("[data-testid=comment-error]").TextContent));

        // Cancel edit restores view mode without saving
        cut.Find("[data-testid=cancel-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=edit-comment-input]"));
            Assert.Empty(cut.FindAll("[data-testid=comment-error]"));
            Assert.Contains("Covering dangling stage transitions", cut.Markup);
        });

        // Delete comment while editing it clears editing state cleanly
        cut.Find("[data-testid=edit-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=edit-comment-input]")));
        cut.Find("[data-testid=delete-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=edit-comment-input]"));
            Assert.Empty(cut.FindAll("[data-testid^='comment-row-']"));
        });
    }

    [Fact]
    public async Task TaskDrawer_DeleteTaskCancel_UnknownTaskId_AndSwitchTaskIdWhileOpen()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var t6 = await GetTaskByTitleAsync(tmc.Id, "Implement Timeline Gantt View");
        var isOpen = true;

        // 1. Unknown TaskId -> "Task not found."
        var unknownCut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, Guid.NewGuid())
            .Add(x => x.IsOpen, true));
        await WaitForAssertionAsync(unknownCut, () => Assert.Contains("Task not found.", unknownCut.Markup));

        // 2. Delete Task ConfirmDialog Cancel preserves task and keeps drawer open
        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, isOpen)
            .Add(x => x.IsOpenChanged, EventCallback.Factory.Create<bool>(this, v => isOpen = v)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=delete-task-btn]")));

        cut.Find("[data-testid=delete-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Task")));
        cut.Find("[data-testid=cancel-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog'][aria-label='Delete Task']"));
            Assert.True(isOpen);
        });
        Assert.NotNull(await TaskService.GetTaskDetailAsync(t5.Id));

        // 3. Switching TaskId while TaskDrawer is already open reloads new task details
        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t6.Id)
            .Add(x => x.IsOpen, isOpen)
            .Add(x => x.IsOpenChanged, EventCallback.Factory.Create<bool>(this, v => isOpen = v)));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal("Implement Timeline Gantt View", cut.Find(".modal-title").TextContent.Trim());
            Assert.Equal("Implement Timeline Gantt View", cut.Find("#td-title").GetAttribute("value"));
        });
    }
}
