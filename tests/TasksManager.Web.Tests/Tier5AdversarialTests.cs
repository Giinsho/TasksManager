using AngleSharp.Html.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TasksManager.Application;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Services;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;
using TasksManager.Domain.Rules;
using TasksManager.Infrastructure;
using TasksManager.Infrastructure.Persistence;
using TasksManager.Web.Components.Features.Projects;
using TasksManager.Web.Components.Features.Workflows;
using TasksManager.Web.Components.Layout;
using TasksManager.Web.Components.Pages;
using TasksManager.Web.Components.ProjectTabs;
using TasksManager.Web.Services;

namespace TasksManager.Web.Tests;

public class Tier5AdversarialTests : M4TestBase
{
    // --- 1. Cross-project mounted switching (C1 Bug 1 / Gap 1 & C2 Bug 2 / Gap 2 & Gap 4) ---

    [Fact]
    public async Task TasksTab_SwitchProjectId_ResetsFiltersModalAndClosesDrawer()
    {
        var tmc = await GetProjectAsync("TMC");
        var cp2 = await GetProjectAsync("CP2");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");

        var cut = Render<TasksTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t5.Id}']")));

        // Activate stage filter, search, and open TaskDrawer on TMC
        cut.Find("[data-testid=filter-stage]").Change(inProgress.Id.ToString());
        cut.Find("[data-testid=tasks-search]").Input("Kanban");
        await WaitForAssertionAsync(cut, () => Assert.Single(cut.FindAll(".kanban-col")));

        cut.Find("[data-testid=tasks-search]").Input(string.Empty);
        var t3 = await GetTaskByTitleAsync(tmc.Id, "Build Kanban Drag-and-Drop Board");
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t3.Id}']")));
        cut.Find($"[data-testid='task-card-{t3.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));

        // Switch mounted TasksTab to CP2 -> filters reset, drawer closes, CP2 board renders
        cut.Render(p => p.Add(x => x.ProjectId, cp2.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=task-drawer]"));
            Assert.Equal(string.Empty, cut.Find("[data-testid=tasks-search]").GetAttribute("value") ?? string.Empty);
            Assert.Equal(Guid.Empty.ToString(), ((IHtmlSelectElement)cut.Find("[data-testid=filter-stage]")).Value);
            Assert.NotEmpty(cut.FindAll(".kanban-col"));
            Assert.Contains("Define Stakeholder Role Matrix", cut.Markup);
        });
    }

    [Fact]
    public async Task TimelineTab_SwitchProjectId_ClosesDrawerAndLoadsNewProject()
    {
        var tmc = await GetProjectAsync("TMC");
        var cp2 = await GetProjectAsync("CP2");

        var cut = Render<TimelineTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll(".gantt-bar")));

        cut.FindAll(".gantt-bar")[0].Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));

        cut.Render(p => p.Add(x => x.ProjectId, cp2.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=task-drawer]"));
            Assert.NotEmpty(cut.FindAll(".gantt"));
            Assert.DoesNotContain("Design Domain Entity Model", cut.Markup);
        });
    }

    [Fact]
    public async Task ProjectDetail_SwitchId_ResetsOpenModalsAndConfirmDialog()
    {
        var tmc = await GetProjectAsync("TMC");
        var cp2 = await GetProjectAsync("CP2");
        NavManager.NavigateTo($"/projects/{tmc.Id}?tab=overview");

        var cut = Render<SwitchProjectHost>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-milestone-btn]")));

        cut.Find("[data-testid=new-milestone-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Milestone")));

        NavManager.NavigateTo($"/projects/{cp2.Id}?tab=overview");
        await cut.InvokeAsync(() => cut.Instance.SwitchTo(cp2.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Equal("Client Portal v2", cut.Find("h1.page-title").TextContent.Trim());
        });
    }

    private sealed class SwitchProjectHost : ComponentBase
    {
        [Parameter] public Guid ProjectId { get; set; }

        public void SwitchTo(Guid nextProjectId)
        {
            ProjectId = nextProjectId;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<int>>(0);
            builder.AddAttribute(1, "Name", "WorkspaceVersion");
            builder.AddAttribute(2, "Value", 0);
            builder.AddAttribute(3, "ChildContent", (RenderFragment)(child =>
            {
                child.OpenComponent<ProjectDetail>(0);
                child.AddAttribute(1, nameof(ProjectDetail.Id), ProjectId);
                child.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    [Fact]
    public async Task SecondaryTabs_SwitchProjectId_ResetsOpenModalsConfirmDialogsAndEditingState()
    {
        var tmc = await GetProjectAsync("TMC");
        var cp2 = await GetProjectAsync("CP2");

        // 1. PeopleTab: open Edit member on TMC -> switch to CP2 -> dialog closed
        var marcus = (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.PersonName == "Marcus Chen");
        var peopleCut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(peopleCut, () => Assert.NotEmpty(peopleCut.FindAll($"[data-testid='edit-member-{marcus.Id}']")));
        peopleCut.Find($"[data-testid='edit-member-{marcus.Id}']").Click();
        await WaitForAssertionAsync(peopleCut, () => Assert.NotNull(FindDialog(peopleCut, "Edit member")));

        peopleCut.Render(p => p.Add(x => x.ProjectId, cp2.Id));
        await WaitForAssertionAsync(peopleCut, () =>
        {
            Assert.Empty(peopleCut.FindAll("[role='dialog']"));
            Assert.Contains("Project team", peopleCut.Markup);
        });

        // 2. ResourcesTab: open Manage Resources & ConfirmDialog on TMC -> switch to CP2 -> dialogs closed
        var alloc = (await ResourceService.GetProjectAllocationsAsync(tmc.Id)).First();
        var resCut = Render<ResourcesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(resCut, () => Assert.NotEmpty(resCut.FindAll($"[data-testid='edit-alloc-{alloc.Id}']")));
        resCut.Find($"[data-testid='edit-alloc-{alloc.Id}']").Click();
        await WaitForAssertionAsync(resCut, () => Assert.NotNull(FindDialog(resCut, "Edit allocation")));

        resCut.Render(p => p.Add(x => x.ProjectId, cp2.Id));
        await WaitForAssertionAsync(resCut, () =>
        {
            Assert.Empty(resCut.FindAll("[role='dialog']"));
            Assert.Contains("Resource allocations", resCut.Markup);
        });

        // 3. ReposTab: open Edit repository on TMC -> switch to CP2 -> dialog closed
        var repo = (await ProjectService.GetRepositoryLinksAsync(tmc.Id)).First();
        var reposCut = Render<ReposTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(reposCut, () => Assert.NotEmpty(reposCut.FindAll($"[data-testid='edit-repo-{repo.Id}']")));
        reposCut.Find($"[data-testid='edit-repo-{repo.Id}']").Click();
        await WaitForAssertionAsync(reposCut, () => Assert.NotNull(FindDialog(reposCut, "Edit repository")));

        reposCut.Render(p => p.Add(x => x.ProjectId, cp2.Id));
        await WaitForAssertionAsync(reposCut, () =>
        {
            Assert.Empty(reposCut.FindAll("[role='dialog']"));
            Assert.DoesNotContain("https://github.com/acme/tasks-manager", reposCut.Markup);
        });

        // 4. TestsTab: open Edit test case on TMC -> switch to CP2 -> dialog closed & TMC test untouched
        var tc = (await QualityService.GetTestCasesAsync(tmc.Id)).First();
        var testsCut = Render<TestsTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(testsCut, () => Assert.NotEmpty(testsCut.FindAll($"[data-testid='edit-test-{tc.Id}']")));
        testsCut.Find($"[data-testid='edit-test-{tc.Id}']").Click();
        await WaitForAssertionAsync(testsCut, () => Assert.NotNull(FindDialog(testsCut, "Edit test case")));

        testsCut.Render(p => p.Add(x => x.ProjectId, cp2.Id));
        await WaitForAssertionAsync(testsCut, () =>
        {
            Assert.Empty(testsCut.FindAll("[role='dialog']"));
            Assert.DoesNotContain(tc.Name, testsCut.Markup);
        });
        Assert.Equal(tc.Name, (await QualityService.GetTestCasesAsync(tmc.Id)).Single(x => x.Id == tc.Id).Name);

        // 5. IssuesTab: open Edit issue on TMC -> switch to CP2 -> dialog closed & TMC issue untouched
        var issue = (await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id))).First();
        var issuesCut = Render<IssuesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(issuesCut, () => Assert.NotEmpty(issuesCut.FindAll($"[data-testid='edit-issue-{issue.Id}']")));
        issuesCut.Find($"[data-testid='edit-issue-{issue.Id}']").Click();
        await WaitForAssertionAsync(issuesCut, () => Assert.NotNull(FindDialog(issuesCut, "Edit issue")));

        issuesCut.Render(p => p.Add(x => x.ProjectId, cp2.Id));
        await WaitForAssertionAsync(issuesCut, () =>
        {
            Assert.Empty(issuesCut.FindAll("[role='dialog']"));
            Assert.DoesNotContain(issue.Title, issuesCut.Markup);
        });
        Assert.Equal(issue.Title, (await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id))).Single(x => x.Id == issue.Id).Title);

        // 6. WorkflowTab: enter _editing = true, switch WorkflowId -> resets _editing = false
        var otherWf = await WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Switch Reset Flow",
            null,
            false,
            [new SaveWorkflowStageRequest(null, "Only", StageCategory.Todo, "#22d3ee", 0, null)],
            []));
        var wfCut = Render<WorkflowTab>(p => p
            .Add(x => x.WorkflowId, tmc.WorkflowId)
            .Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(wfCut, () => Assert.NotEmpty(wfCut.FindAll("[data-testid=edit-workflow-btn]")));
        wfCut.Find("[data-testid=edit-workflow-btn]").Click();
        await WaitForAssertionAsync(wfCut, () => Assert.NotEmpty(wfCut.FindAll("[data-testid=workflow-editor]")));

        wfCut.Render(p => p
            .Add(x => x.WorkflowId, otherWf.Id)
            .Add(x => x.ProjectId, cp2.Id));
        await WaitForAssertionAsync(wfCut, () =>
        {
            Assert.Empty(wfCut.FindAll("[data-testid=workflow-editor]"));
            Assert.Contains("Switch Reset Flow", wfCut.Markup);
        });
    }

    // --- 2. TaskDrawer adversarial & edge cases (C1 Bugs 2-4, Gaps 2, 3, 7) ---

    [Fact]
    public async Task TaskDrawer_MoveStageButton_PreservesUnsavedDetailsEdits_AndUpdatesCompletedAt()
    {
        var tmc = await GetProjectAsync("TMC");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");

        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, t5.Id)
            .Add(x => x.IsOpen, true));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#td-title")));

        cut.Find("#td-title").Input("Unsaved Title During Move");
        cut.Find("#td-desc").Change("Unsaved Desc During Move");

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Start Work").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("In Progress", cut.Find(".modal-subtitle").TextContent);
            Assert.Equal("Unsaved Title During Move", cut.Find("#td-title").GetAttribute("value"));
            Assert.Equal("Unsaved Desc During Move", cut.Find("#td-desc").GetAttribute("value"));
        });

        // Move through Review -> Done to verify CompletedAt sets and displays, then Reopen clears it
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Request Review").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Review", cut.Find(".modal-subtitle").TextContent));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Approve").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Done", cut.Find(".modal-subtitle").TextContent);
            Assert.Contains("Completed:", cut.Markup);
            Assert.Equal("Unsaved Title During Move", cut.Find("#td-title").GetAttribute("value"));
        });
        Assert.NotNull((await TaskService.GetTaskDetailAsync(t5.Id))!.CompletedAt);

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Reopen").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("In Progress", cut.Find(".modal-subtitle").TextContent);
            Assert.DoesNotContain("Completed:", cut.Markup);
        });
        Assert.Null((await TaskService.GetTaskDetailAsync(t5.Id))!.CompletedAt);
        Assert.Equal(inProgress.Id, (await TaskService.GetTaskDetailAsync(t5.Id))!.StageId);
    }

    [Fact]
    public async Task TaskDrawer_DeleteParentTask_PromotesSubtasksToTopLevelAndRemovesDependencies()
    {
        var tmc = await GetProjectAsync("TMC");
        var parent = await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest("Parent To Delete"));
        var child = await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest("Promoted Subtask", ParentTaskId: parent.Id));
        var other = await GetTaskByTitleAsync(tmc.Id, "Design Domain Entity Model");
        await TaskService.AddDependencyAsync(parent.Id, other.Id);

        var isOpen = true;
        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, parent.Id)
            .Add(x => x.IsOpen, isOpen)
            .Add(x => x.IsOpenChanged, EventCallback.Factory.Create<bool>(this, v => isOpen = v)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=delete-task-btn]")));

        cut.Find("[data-testid=delete-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Task")));
        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.False(isOpen));

        Assert.Null(await TaskService.GetTaskDetailAsync(parent.Id));
        var promoted = await TaskService.GetTaskDetailAsync(child.Id);
        Assert.NotNull(promoted);
        Assert.Null(promoted.ParentTaskId);
        var otherDetail = await TaskService.GetTaskDetailAsync(other.Id);
        Assert.DoesNotContain(otherDetail!.Dependents, d => d.TaskId == parent.Id);
    }

    [Fact]
    public async Task TaskDrawer_SectionErrors_MaxLength_WipSubtask_UnspecifiedTime_AnonymousComment_Duration_AndEscapeReset()
    {
        var wf = await WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Wip1 First Stage",
            null,
            false,
            [
                new SaveWorkflowStageRequest(null, "Inbox", StageCategory.Todo, "#22d3ee", 0, WipLimit: 1),
                new SaveWorkflowStageRequest(null, "Done", StageCategory.Done, "#a3e635", 1, null)
            ],
            []));
        var proj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Drawer Edge Project", "DEP", wf.Id));

        // Task with <1d duration (6 hours) and task with >=1d duration (4 days)
        var shortTask = await TaskService.CreateTaskAsync(proj.Id, new CreateTaskRequest(
            "Short Duration Task",
            StartDate: new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc),
            DueDate: new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc)));

        var isOpen = true;
        var cut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, proj.Id)
            .Add(x => x.TaskId, shortTask.Id)
            .Add(x => x.IsOpen, isOpen)
            .Add(x => x.IsOpenChanged, EventCallback.Factory.Create<bool>(this, v => isOpen = v)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));

        // Verify maxlength attributes & <1d duration
        Assert.Equal("200", cut.Find("[data-testid=new-subtask-input]").GetAttribute("maxlength"));
        Assert.Equal("500", cut.Find("[data-testid=time-note-input]").GetAttribute("maxlength"));
        Assert.Contains("Duration: 6h", cut.Markup);

        // Subtask blocked by WIP limit (1/1 in Inbox) -> routes to [data-testid=subtask-error], NOT drawer-error
        cut.Find("[data-testid=new-subtask-input]").Input("Blocked Subtask");
        cut.Find("[data-testid=add-subtask-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("WIP", cut.Find("[data-testid=subtask-error]").TextContent, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(cut.FindAll("[data-testid=drawer-error]"));
        });

        // >500 char time note -> routes to [data-testid=time-error], NOT drawer-error
        cut.Find("[data-testid=time-hours-input]").Change("1");
        cut.Find("[data-testid=time-note-input]").Change(new string('N', 501));
        cut.Find("[data-testid=log-time-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("500", cut.Find("[data-testid=time-error]").TextContent);
            Assert.Empty(cut.FindAll("[data-testid=drawer-error]"));
        });

        // >4000 char comment -> routes to [data-testid=comment-error], NOT drawer-error
        cut.Find("[data-testid=comment-input]").Input(new string('C', 4001));
        cut.Find("[data-testid=add-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("4000", cut.Find("[data-testid=comment-error]").TextContent);
            Assert.Empty(cut.FindAll("[data-testid=drawer-error]"));
        });

        // Unspecified person + cleared date -> defaults LoggedDate to UtcNow.Date, PersonId == null
        cut.Find("[data-testid=time-person-select]").Change(Guid.Empty.ToString());
        cut.Find("[data-testid=time-date-input]").Change(string.Empty);
        cut.Find("[data-testid=time-note-input]").Change("Unspecified time log");
        cut.Find("[data-testid=log-time-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Unspecified time log", cut.Markup));
        var afterTime = await TaskService.GetTaskDetailAsync(shortTask.Id);
        Assert.Single(afterTime!.TimeEntries);
        Assert.Null(afterTime.TimeEntries[0].PersonId);
        Assert.Equal(DateTime.UtcNow.Date, afterTime.TimeEntries[0].LoggedDate.Date);

        // Anonymous comment -> AuthorId == null, renders "Unknown"
        cut.Find("[data-testid=comment-author-select]").Change(Guid.Empty.ToString());
        cut.Find("[data-testid=comment-input]").Input("Anonymous note");
        cut.Find("[data-testid=add-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Anonymous note", cut.Markup);
            Assert.Contains("Unknown", cut.Markup);
        });
        Assert.Null((await TaskService.GetTaskDetailAsync(shortTask.Id))!.Comments[0].AuthorId);

        // Dirty sub-forms + Escape close -> reopen resets sub-forms
        cut.Find("[data-testid=new-subtask-input]").Input("Dirty Subtask");
        cut.Find("[data-testid=time-note-input]").Change("Dirty Note");
        cut.Find("[data-testid=comment-input]").Input("Dirty Comment");

        cut.Find("[role='dialog']").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        await WaitForAssertionAsync(cut, () => Assert.False(isOpen));

        cut.Render(p => p
            .Add(x => x.ProjectId, proj.Id)
            .Add(x => x.TaskId, shortTask.Id)
            .Add(x => x.IsOpen, false));
        cut.Render(p => p
            .Add(x => x.ProjectId, proj.Id)
            .Add(x => x.TaskId, shortTask.Id)
            .Add(x => x.IsOpen, true));
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(string.Empty, cut.Find("[data-testid=new-subtask-input]").GetAttribute("value") ?? string.Empty);
            Assert.Equal(string.Empty, cut.Find("[data-testid=time-note-input]").GetAttribute("value") ?? string.Empty);
            Assert.Equal(string.Empty, cut.Find("[data-testid=comment-input]").GetAttribute("value") ?? string.Empty);
        });

        // >= 1d duration (4 days)
        var tmc = await GetProjectAsync("TMC");
        var longTask = await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest(
            "Long Duration Task",
            StartDate: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            DueDate: new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc)));
        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, longTask.Id)
            .Add(x => x.IsOpen, true));
        await WaitForAssertionAsync(cut, () => Assert.Contains("Duration: 4d", cut.Markup));
    }

    // --- 3. ProjectDetail & TaskDrawer concurrent delete + workflow change + validation + Back to Projects ---

    [Fact]
    public async Task ProjectDetail_AndTaskDrawer_ConcurrentDelete_ClosesConfirmDialogAndRefreshesCleanly()
    {
        var tmc = await GetProjectAsync("TMC");
        var tempMs = await ProjectService.CreateMilestoneAsync(tmc.Id, new SaveMilestoneRequest("Race Milestone"));

        var pdCut = RenderProjectDetail(tmc.Id, tab: "overview");
        await WaitForAssertionAsync(pdCut, () => Assert.NotEmpty(pdCut.FindAll($"[data-testid='delete-milestone-{tempMs.Id}']")));

        pdCut.Find($"[data-testid='delete-milestone-{tempMs.Id}']").Click();
        await WaitForAssertionAsync(pdCut, () => Assert.NotNull(FindDialog(pdCut, "Delete Milestone")));

        // Concurrent delete before user clicks Confirm
        await ProjectService.DeleteMilestoneAsync(tempMs.Id);
        pdCut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(pdCut, () =>
        {
            Assert.Empty(pdCut.FindAll("[role='dialog']"));
            Assert.Empty(pdCut.FindAll($"[data-testid='milestone-row-{tempMs.Id}']"));
            Assert.Contains(ToastService.Messages, m => m.Title == "Action failed");
        });

        // TaskDrawer concurrent delete before Confirm
        var tempTask = await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest("Race Task"));
        var isOpen = true;
        var changed = 0;
        var tdCut = Render<TaskDrawer>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.TaskId, tempTask.Id)
            .Add(x => x.IsOpen, isOpen)
            .Add(x => x.IsOpenChanged, EventCallback.Factory.Create<bool>(this, v => isOpen = v))
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        await WaitForAssertionAsync(tdCut, () => Assert.NotEmpty(tdCut.FindAll("[data-testid=delete-task-btn]")));
        tdCut.Find("[data-testid=delete-task-btn]").Click();
        await WaitForAssertionAsync(tdCut, () => Assert.NotNull(FindDialog(tdCut, "Delete Task")));

        await TaskService.DeleteTaskAsync(tempTask.Id);
        tdCut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(tdCut, () =>
        {
            Assert.Empty(tdCut.FindAll("[aria-label='Delete Task']"));
            Assert.False(isOpen);
            Assert.True(changed >= 1);
            Assert.Contains(ToastService.Messages, m => m.Title == "Delete failed");
        });
    }

    [Fact]
    public async Task ProjectDetail_EditWorkflowValidationAndUnknownBackToProjects()
    {
        var tmc = await GetProjectAsync("TMC");
        var customWf = await WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Alternate Flow",
            null,
            false,
            [
                new SaveWorkflowStageRequest(null, "Alpha", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Omega", StageCategory.Done, "#a3e635", 1, null)
            ],
            []));

        // 1. TMC has tasks -> changing WorkflowId is blocked; blank name/key validation also checked
        var cut = RenderProjectDetail(tmc.Id, tab: "overview");
        cut.Find("[data-testid=edit-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#proj-workflow")));

        cut.Find("#proj-name").Change("   ");
        cut.Find("#proj-key").Input("   ");
        cut.Find("[data-testid=save-project-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=project-form-errors]").TextContent;
            Assert.Contains("Project name is required.", err);
            Assert.Contains("Project key is required.", err);
        });

        cut.Find("#proj-name").Change(tmc.Name);
        cut.Find("#proj-key").Input(tmc.Key);
        cut.Find("#proj-workflow").Change(customWf.Id.ToString());
        cut.Find("[data-testid=save-project-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("while it still has tasks", cut.Find("[data-testid=project-form-errors]").TextContent, StringComparison.OrdinalIgnoreCase));

        FindDialog(cut, "Edit Project: TMC").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // Milestone >1000-char description validation
        cut.Find("[data-testid=new-milestone-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Milestone")));
        cut.Find("#ms-name").Input("Long Desc MS");
        cut.Find("#ms-desc").Change(new string('D', 1001));
        cut.Find("[data-testid=save-milestone-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("1000", cut.Find("[data-testid=milestone-form-error]").TextContent));
        FindDialog(cut, "New Milestone").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // 2. Empty project -> changing WorkflowId succeeds & updates StageBreakdown and badge
        var emptyProj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Empty Workflow Switch", "EWS", tmc.WorkflowId));
        var emptyCut = RenderProjectDetail(emptyProj.Id, tab: "overview");
        emptyCut.Find("[data-testid=edit-project-btn]").Click();
        await WaitForAssertionAsync(emptyCut, () => Assert.NotEmpty(emptyCut.FindAll("#proj-workflow")));

        emptyCut.Find("#proj-workflow").Change(customWf.Id.ToString());
        emptyCut.Find("[data-testid=save-project-btn]").Click();

        await WaitForAssertionAsync(emptyCut, () =>
        {
            Assert.Empty(emptyCut.FindAll("[role='dialog']"));
            Assert.Contains("Alternate Flow", emptyCut.Markup);
            Assert.Contains("Alpha", emptyCut.Markup);
            Assert.Contains("Omega", emptyCut.Markup);
        });

        // 3. Unknown project "Back to Projects" button navigates to /projects
        var unknownCut = RenderProjectDetail(Guid.NewGuid());
        unknownCut.Find("[data-testid=empty-state-action]").Click();
        Assert.EndsWith("/projects", NavManager.Uri);
    }

    // --- 4. TopBar & MainLayout untested interactive paths (C1 Gap 4) ---

    [Fact]
    public async Task TopBar_SearchEmptyNoMatchesEscapeAndClose_BehaveCorrectly()
    {
        var cut = Render<TopBar>();

        // 1. No-match empty state
        cut.Find("[data-testid=global-search-input]").Input("zzz-no-match-999");
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("No matches for \"zzz-no-match-999\"", cut.Find("[data-testid=search-results]").TextContent));

        // 2. Close button closes popover
        cut.Find("[data-testid=search-results] button").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=search-results]")));

        // 3. Escape closes search popover
        cut.Find("[data-testid=global-search-input]").Input("TasksManager");
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=search-results]")));
        cut.Find("[data-testid=global-search-input]").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=search-results]")));

        // 4. Clearing search input closes popover
        cut.Find("[data-testid=global-search-input]").Input("TasksManager");
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=search-results]")));
        cut.Find("[data-testid=global-search-input]").Input(string.Empty);
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=search-results]")));

        // 5. Escape closes + New menu
        cut.Find("[data-testid=quick-create-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=quick-create-menu]")));
        cut.Find(".dropdown-anchor").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=quick-create-menu]")));
    }

    [Fact]
    public async Task MainLayout_QuickCreateProjectPersonIssue_ValidationErrors_AndSidebarCollapse()
    {
        var tmc = await GetProjectAsync("TMC");
        NavManager.NavigateTo($"/projects/{tmc.Id}?tab=overview");

        var cut = Render<MainLayout>(p => p.Add(m => m.Body, (RenderFragment)(b =>
        {
            b.OpenComponent<ProjectDetail>(0);
            b.AddAttribute(1, nameof(ProjectDetail.Id), tmc.Id);
            b.CloseComponent();
        })));

        // 1. Sidebar collapse toggle
        Assert.DoesNotContain("collapsed", cut.Find("aside.sidebar").ClassList);
        cut.Find("[data-testid=sidebar-toggle]").Click();
        Assert.Contains("collapsed", cut.Find("aside.sidebar").ClassList);
        cut.Find("[data-testid=sidebar-toggle]").Click();
        Assert.DoesNotContain("collapsed", cut.Find("aside.sidebar").ClassList);

        // 2. Quick Create Task validation error
        cut.Find("[data-testid=quick-create-btn]").Click();
        cut.Find("[data-testid=quick-new-task]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Quick Create Task")));
        FindDialog(cut, "Quick Create Task").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Task title is required.", FindDialog(cut, "Quick Create Task").TextContent));
        FindDialog(cut, "Quick Create Task").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // 3. Quick Create Person validation error + valid save
        cut.Find("[data-testid=quick-create-btn]").Click();
        cut.Find("[data-testid=quick-new-person]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Quick Create Person")));
        FindDialog(cut, "Quick Create Person").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Full name is required.", FindDialog(cut, "Quick Create Person").TextContent));

        cut.Find("#qp-name").Change("Quick Created Person");
        FindDialog(cut, "Quick Create Person").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.EndsWith("/people", NavManager.Uri);
        Assert.Contains(await PeopleService.GetPeopleAsync(), p => p.FullName == "Quick Created Person");

        // 4. Quick Create Issue validation error + valid save
        cut.Find("[data-testid=quick-create-btn]").Click();
        cut.Find("[data-testid=quick-new-issue]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Quick Log Issue")));
        FindDialog(cut, "Quick Log Issue").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Issue title is required.", FindDialog(cut, "Quick Log Issue").TextContent));

        cut.Find("#qi-title").Change("Quick Logged Issue");
        FindDialog(cut, "Quick Log Issue").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.EndsWith("/issues", NavManager.Uri);
        Assert.Contains(await QualityService.GetIssuesAsync(new IssueFilterRequest()), i => i.Title == "Quick Logged Issue");

        // 5. Quick Create Project -> creates project and navigates
        cut.Find("[data-testid=quick-create-btn]").Click();
        cut.Find("[data-testid=quick-new-project]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Create Project")));
        cut.Find("#proj-name").Change("Quick Created Project");
        cut.Find("#proj-key").Input("QCP");
        cut.Find("[data-testid=save-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        var createdProj = await GetProjectAsync("QCP");
        Assert.EndsWith($"/projects/{createdProj.Id}", NavManager.Uri);
    }

    // --- 5. TasksTab & TimelineTab edge cases (C1 Gaps 6, 8) ---

    [Fact]
    public async Task TasksTab_BoardCardClickUpdatesParentBadge_EmptyColumnPlaceholder_DoneStageCompletedAt_AndUnknownProject()
    {
        var tmc = await GetProjectAsync("TMC");
        var done = await GetStageByNameAsync(tmc.WorkflowId, "Done");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");

        // 1. Unknown project renders "No board" EmptyState
        var unknownCut = Render<TasksTab>(p => p.Add(x => x.ProjectId, Guid.NewGuid()));
        await WaitForAssertionAsync(unknownCut, () =>
            Assert.Contains("No board", unknownCut.Find("[data-testid=empty-state]").TextContent));

        // 2. Board card click -> TaskDrawer delete -> ProjectDetail Tasks(N) badge decrements
        var pdCut = RenderProjectDetail(tmc.Id, tab: "tasks");
        await WaitForAssertionAsync(pdCut, () => Assert.Contains("9", pdCut.Find("[data-tab=tasks]").TextContent));

        pdCut.Find($"[data-testid='task-card-{t5.Id}']").Click();
        await WaitForAssertionAsync(pdCut, () => Assert.NotEmpty(pdCut.FindAll("[data-testid=task-drawer]")));
        pdCut.Find("[data-testid=delete-task-btn]").Click();
        await WaitForAssertionAsync(pdCut, () => Assert.NotNull(FindDialog(pdCut, "Delete Task")));
        pdCut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(pdCut, () =>
        {
            Assert.Empty(pdCut.FindAll($"[data-testid='task-card-{t5.Id}']"));
            Assert.Contains("8", pdCut.Find("[data-tab=tasks]").TextContent);
        });

        // 3. Filter leaving empty columns renders "No tasks" placeholder
        pdCut.Find("[data-testid=tasks-search]").Input("Design Domain Entity Model");
        await WaitForAssertionAsync(pdCut, () => Assert.Contains("No tasks", pdCut.Find(".kanban").TextContent));
        pdCut.Find("[data-testid=tasks-search]").Input(string.Empty);

        // 4. Creating a task directly in Done stage sets CompletedAt
        pdCut.Find("[data-testid=new-task-btn]").Click();
        await WaitForAssertionAsync(pdCut, () => Assert.NotNull(FindDialog(pdCut, "New Task")));
        pdCut.Find("#nt-title").Input("Instant Done Task");
        pdCut.Find("#nt-stage").Change(done.Id.ToString());
        pdCut.Find("[data-testid=create-task-submit]").Click();

        await WaitForAssertionAsync(pdCut, () => Assert.Contains("Instant Done Task", pdCut.Markup));
        var doneTask = await GetTaskByTitleAsync(tmc.Id, "Instant Done Task");
        var doneDetail = await TaskService.GetTaskDetailAsync(doneTask.Id);
        Assert.NotNull(doneDetail!.CompletedAt);
    }

    [Fact]
    public async Task TimelineTab_UnscheduledPartialDatesClickable_AndLongSpanDynamicTicks()
    {
        var wf = await GetWorkflowByNameAsync("Software Delivery");
        var proj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Timeline Edge", "TLE", wf.Id));
        var now = DateTime.UtcNow.Date;

        // Task with only StartDate and task with only DueDate -> both unscheduled
        var onlyStart = await TaskService.CreateTaskAsync(proj.Id, new CreateTaskRequest("Only Start Task", StartDate: now));
        var onlyDue = await TaskService.CreateTaskAsync(proj.Id, new CreateTaskRequest("Only Due Task", DueDate: now.AddDays(3)));

        var cut = Render<TimelineTab>(p => p.Add(x => x.ProjectId, proj.Id));
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll(".gantt"));
            Assert.Contains("Nothing scheduled", cut.Find("[data-testid=empty-state]").TextContent);
            Assert.Contains("Unscheduled (2)", cut.Markup);
        });

        // Clicking an unscheduled task opens TaskDrawer
        cut.FindAll(".card-raised").First(r => r.TextContent.Contains(onlyStart.Title)).Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]"));
            Assert.Equal(onlyStart.Title, cut.Find(".modal-title").TextContent.Trim());
        });

        // Long span (>30 days) renders bounded dynamic ticks
        await TaskService.CreateTaskAsync(proj.Id, new CreateTaskRequest(
            "Long Span Task",
            StartDate: now,
            DueDate: now.AddDays(90)));
        var longCut = Render<TimelineTab>(p => p.Add(x => x.ProjectId, proj.Id));
        await WaitForAssertionAsync(longCut, () =>
        {
            var ticks = longCut.FindAll(".gantt-tick");
            Assert.InRange(ticks.Count, 2, 10);
            Assert.Contains("Only Due Task", longCut.Markup);
        });
    }

    // --- 6. CrossFeature live TabStrip badge propagation (C2 Gap 3) ---

    [Fact]
    public async Task CrossFeature_LiveTabStripBadges_PropagateFromTestsTabAndIssuesTab()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id, tab: "tests");

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("4", cut.Find("[data-tab=tests]").TextContent);
            Assert.Contains("3", cut.Find("[data-tab=issues]").TextContent);
        });

        // Create test -> Tests badge 4 -> 5
        cut.Find("[data-testid=new-test-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New test case")));
        cut.Find("#tc-name").Change("Badge Sync Test");
        cut.Find("#tc-target").Change("BadgeSync");
        FindDialog(cut, "New test case").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("5", cut.Find("[data-tab=tests]").TextContent));

        var createdTest = (await QualityService.GetTestCasesAsync(tmc.Id)).Single(x => x.Name == "Badge Sync Test");
        cut.Find($"[data-testid='delete-test-{createdTest.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Test Case")));
        cut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("4", cut.Find("[data-tab=tests]").TextContent));

        // Issues tab: create Open issue -> Issues badge 3 -> 4, resolve -> 3, reopen -> 4, delete -> 3
        cut.Find("[data-tab=issues]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-issue-btn]")));

        cut.Find("[data-testid=new-issue-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New issue")));
        cut.Find("#is-title").Change("Badge Sync Issue");
        FindDialog(cut, "New issue").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("4", cut.Find("[data-tab=issues]").TextContent));

        var createdIssue = (await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id)))
            .Single(x => x.Title == "Badge Sync Issue");
        cut.Find($"[data-testid='issue-status-{createdIssue.Id}']").Change(IssueStatus.Resolved.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Contains("3", cut.Find("[data-tab=issues]").TextContent));

        cut.Find($"[data-testid='issue-status-{createdIssue.Id}']").Change(IssueStatus.Open.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Contains("4", cut.Find("[data-tab=issues]").TextContent));

        cut.Find($"[data-testid='delete-issue-{createdIssue.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Issue")));
        cut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("3", cut.Find("[data-tab=issues]").TextContent));
    }

    // --- 7. WorkflowEditor validation, stage swap & unchecking transitions (C2 Gap 4) ---

    [Fact]
    public async Task WorkflowEditor_InvalidHexColorWipZero_StageSwapAndUncheckTransition_Persist()
    {
        var wf = await WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Swap Flow",
            null,
            false,
            [
                new SaveWorkflowStageRequest(null, "Alpha", StageCategory.Todo, "#22d3ee", 0, 2),
                new SaveWorkflowStageRequest(null, "Beta", StageCategory.Done, "#a3e635", 1, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Alpha", "Beta", "Finish"),
                new SaveWorkflowTransitionRequest("Beta", "Alpha", "Reopen")
            ]));

        var cut = Render<WorkflowEditor>(p => p.Add(x => x.Workflow, wf));
        await WaitForAssertionAsync(cut, () => Assert.Equal(2, cut.FindAll("[data-testid=stage-row]").Count));

        // 1. Invalid hex color + WipLimit <= 0
        cut.FindAll("[data-testid=stage-row]")[0].QuerySelector("input[aria-label='Stage color']")!.Change("#123");
        cut.FindAll("[data-testid=stage-row]")[0].QuerySelector("input[aria-label='WIP limit']")!.Change("0");
        cut.Find("[data-testid=save-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=workflow-editor-errors]").TextContent;
            Assert.False(string.IsNullOrWhiteSpace(err));
        });

        cut.FindAll("[data-testid=stage-row]")[0].QuerySelector("input[aria-label='Stage color']")!.Change("#22d3ee");
        cut.FindAll("[data-testid=stage-row]")[0].QuerySelector("input[aria-label='WIP limit']")!.Change("2");

        // 2. Swap stage names Alpha <-> Beta & uncheck Beta -> Alpha transition
        cut.FindAll("[data-testid=stage-row]")[0].QuerySelector("input[aria-label='Stage name']")!.Change("Beta");
        cut.FindAll("[data-testid=stage-row]")[1].QuerySelector("input[aria-label='Stage name']")!.Change("Alpha");
        cut.Find("input[aria-label='Allow transition from Alpha to Beta']").Change(false);

        cut.Find("[data-testid=save-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=workflow-editor-errors]")));
        var updated = await WorkflowService.GetWorkflowByIdAsync(wf.Id);
        Assert.Equal("Beta", updated!.Stages.OrderBy(s => s.Order).First().Name);
        Assert.Equal("Alpha", updated.Stages.OrderBy(s => s.Order).Last().Name);
        Assert.Single(updated.Transitions);
        Assert.Equal("Beta", updated.Transitions[0].FromStageName);
        Assert.Equal("Alpha", updated.Transitions[0].ToStageName);
    }

    // --- 8. PeopleTab rejoin conflict, ExecuteConfirmAsync catch paths, and setting LeftAt (C2 Gap 5) ---

    [Fact]
    public async Task PeopleTab_RejoinConflict_ConfirmErrorCatchPaths_AndSetValidLeftAt()
    {
        var tmc = await GetProjectAsync("TMC");
        var hannah = await GetPersonByNameAsync("Hannah Brooks");
        var marcus = (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.PersonName == "Marcus Chen");
        var role = await GetRoleByNameAsync("Product Manager");

        var hannahLeft = (await PeopleService.GetProjectMembersAsync(tmc.Id, includeLeft: true))
            .Single(m => m.PersonName == "Hannah Brooks");

        // Make Hannah also have a second active membership on TMC
        await PeopleService.AddProjectMemberAsync(tmc.Id, new AddProjectMemberRequest(hannah.Id, role.Id, AllocationPercent: 10));

        var cut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='edit-member-{hannahLeft.Id}']")));

        // 1. Rejoin conflict when clearing LeftAt on old left membership
        cut.Find($"[data-testid='edit-member-{hannahLeft.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit member")));
        cut.Find("#pm-left").Change(string.Empty);
        FindDialog(cut, "Edit member").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("already has another active membership", cut.Find("[data-testid=member-form-errors]").TextContent));
        FindDialog(cut, "Edit member").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // 2. Edit Marcus to set valid LeftAt >= JoinedAt
        cut.Find($"[data-testid='edit-member-{marcus.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit member")));
        cut.Find("#pm-joined").Change("2026-01-10");
        cut.Find("#pm-left").Change("2026-02-01");
        FindDialog(cut, "Edit member").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        var marcusUpdated = (await PeopleService.GetProjectMembersAsync(tmc.Id, includeLeft: true)).Single(m => m.Id == marcus.Id);
        Assert.False(marcusUpdated.IsActive);
        Assert.Equal(new DateTime(2026, 2, 1), marcusUpdated.LeftAt!.Value.Date);

        // 3. ExecuteConfirmAsync DomainException (future JoinedAt -> Leave fails)
        var futurePerson = await PeopleService.CreatePersonAsync(new SavePersonRequest("Future Joiner"));
        var futureMember = await PeopleService.AddProjectMemberAsync(
            tmc.Id,
            new AddProjectMemberRequest(futurePerson.Id, role.Id, JoinedAt: DateTime.UtcNow.Date.AddDays(30)));
        cut.Render(p => p.Add(x => x.ProjectId, tmc.Id).Add(x => x.RefreshToken, 1));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='leave-member-{futureMember.Id}']")));

        cut.Find($"[data-testid='leave-member-{futureMember.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Mark Member as Left")));
        cut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains(ToastService.Messages, m => m.Title == "Action failed");
        });

        // 4. ExecuteConfirmAsync NotFoundException (concurrent remove before Confirm)
        cut.Find($"[data-testid='remove-member-{futureMember.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Remove Project Member")));
        await PeopleService.RemoveProjectMemberAsync(futureMember.Id);
        cut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Empty(cut.FindAll($"[data-testid='remove-member-{futureMember.Id}']"));
        });
    }

    // --- 9. ResourcesTab OnChanged, zero-capacity over-allocated, edit validation, concurrent delete (C2 Gap 6) ---

    [Fact]
    public async Task ResourcesTab_OnChanged_ZeroCapacityOverAllocated_EditValidation_AndConcurrentDelete()
    {
        var tmc = await GetProjectAsync("TMC");
        var changed = 0;

        // Zero-capacity resource with allocation
        var zeroCap = await ResourceService.CreateResourceAsync(new SaveResourceRequest("Zero Cap Pool", ResourceType.Budget, 0m, "USD", 1m));
        await ResourceService.AllocateResourceAsync(tmc.Id, new SaveResourceAllocationRequest(zeroCap.Id, 10m));

        var cut = Render<ResourcesTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Zero Cap Pool", cut.Markup);
            Assert.Contains("Over-allocated", cut.Markup);
        });

        var alloc = (await ResourceService.GetProjectAllocationsAsync(tmc.Id)).Single(a => a.ResourceId == zeroCap.Id);

        // Edit allocation EndDate < StartDate -> error
        cut.Find($"[data-testid='edit-alloc-{alloc.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit allocation")));
        cut.Find("#ra-s").Change("2026-12-20");
        cut.Find("#ra-e").Change("2026-12-01");
        FindDialog(cut, "Edit allocation").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.False(string.IsNullOrWhiteSpace(cut.Find("[data-testid=alloc-form-errors]").TextContent)));
        cut.Find("#ra-e").Change("2026-12-30");
        FindDialog(cut, "Edit allocation").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.True(changed >= 1));

        var prevChanged = changed;

        // Create resource -> OnChanged fires
        cut.Find("[data-testid=new-resource-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Resource")));
        var newModal = FindDialog(cut, "New Resource");
        newModal.QuerySelector("#res-name")!.Change("OnChanged Res");
        newModal.QuerySelector("#res-unit")!.Change("units");
        newModal.QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.True(changed > prevChanged));

        prevChanged = changed;

        // Concurrent delete allocation before Confirm -> NotFoundException toast & dialog closed
        cut.Find($"[data-testid='delete-alloc-{alloc.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Allocation")));
        await ResourceService.DeleteAllocationAsync(alloc.Id);
        cut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains(ToastService.Messages, m => m.Title == "Not found");
            Assert.True(changed > prevChanged);
        });
    }

    // --- 10. TestsTab / IssuesTab / ReposTab edit validation & concurrent delete (C2 Gaps 7, 8) ---

    [Fact]
    public async Task QualityAndReposTabs_EditValidation_ConcurrentTaskAndEntityDelete_AndIssuesSummaryBadges()
    {
        var tmc = await GetProjectAsync("TMC");

        // 1. TestsTab: edit blank validation, concurrent linked task delete, concurrent test delete
        var tempTask = await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest("Linked Temp Task"));
        var tc = await QualityService.CreateTestCaseAsync(tmc.Id, new SaveTestCaseRequest("Edit Val TC", "Target.cs", TaskId: tempTask.Id));
        var testsCut = Render<TestsTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(testsCut, () => Assert.NotEmpty(testsCut.FindAll($"[data-testid='edit-test-{tc.Id}']")));

        testsCut.Find($"[data-testid='edit-test-{tc.Id}']").Click();
        await WaitForAssertionAsync(testsCut, () => Assert.NotNull(FindDialog(testsCut, "Edit test case")));
        testsCut.Find("#tc-name").Change("   ");
        testsCut.Find("#tc-target").Change("   ");
        FindDialog(testsCut, "Edit test case").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(testsCut, () =>
        {
            var err = testsCut.Find("[data-testid=test-form-errors]").TextContent;
            Assert.Contains("Test case name is required.", err);
            Assert.Contains("Target is required.", err);
        });

        testsCut.Find("#tc-name").Change("Edit Val TC");
        testsCut.Find("#tc-target").Change("Target.cs");
        await TaskService.DeleteTaskAsync(tempTask.Id);
        FindDialog(testsCut, "Edit test case").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(testsCut, () =>
            Assert.False(string.IsNullOrWhiteSpace(testsCut.Find("[data-testid=test-form-errors]").TextContent)));
        FindDialog(testsCut, "Edit test case").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        testsCut.Find($"[data-testid='delete-test-{tc.Id}']").Click();
        await WaitForAssertionAsync(testsCut, () => Assert.NotNull(FindDialog(testsCut, "Delete Test Case")));
        await QualityService.DeleteTestCaseAsync(tc.Id);
        testsCut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(testsCut, () =>
        {
            Assert.Empty(testsCut.FindAll("[role='dialog']"));
            Assert.Empty(testsCut.FindAll($"[data-testid='delete-test-{tc.Id}']"));
        });

        // 2. IssuesTab: summary badges, combined empty filter, edit blank validation, concurrent task & issue delete
        var tempTask2 = await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest("Linked Issue Temp Task"));
        var iss = await QualityService.CreateIssueAsync(tmc.Id, new SaveIssueEntryRequest(IssueSeverity.Warning, "Edit Val Issue", TaskId: tempTask2.Id));
        var issuesCut = Render<IssuesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(issuesCut, () =>
        {
            var summary = issuesCut.Find("[data-testid=issues-status-summary]").TextContent;
            Assert.Contains("Open:", summary);
            Assert.Contains("Acknowledged:", summary);
            Assert.Contains("Resolved:", summary);
        });

        // Combined search + status + severity empty state
        issuesCut.Find("[data-testid=issues-search-input]").Input("nonexistent-xyz");
        issuesCut.Find("[data-testid=issues-status-filter]").Change(IssueStatus.Open.ToString());
        issuesCut.Find("[data-testid=issues-severity-filter]").Change(IssueSeverity.Critical.ToString());
        await WaitForAssertionAsync(issuesCut, () => Assert.Contains("No issues", issuesCut.Find("[data-testid=empty-state]").TextContent));
        issuesCut.Find("[data-testid=issues-search-input]").Input(string.Empty);
        issuesCut.Find("[data-testid=issues-status-filter]").Change(string.Empty);
        issuesCut.Find("[data-testid=issues-severity-filter]").Change(string.Empty);
        await WaitForAssertionAsync(issuesCut, () => Assert.NotEmpty(issuesCut.FindAll($"[data-testid='edit-issue-{iss.Id}']")));

        issuesCut.Find($"[data-testid='edit-issue-{iss.Id}']").Click();
        await WaitForAssertionAsync(issuesCut, () => Assert.NotNull(FindDialog(issuesCut, "Edit issue")));
        issuesCut.Find("#is-title").Change("   ");
        FindDialog(issuesCut, "Edit issue").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(issuesCut, () =>
            Assert.Contains("Issue title is required.", issuesCut.Find("[data-testid=issue-form-errors]").TextContent));

        issuesCut.Find("#is-title").Change("Edit Val Issue");
        await TaskService.DeleteTaskAsync(tempTask2.Id);
        FindDialog(issuesCut, "Edit issue").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(issuesCut, () =>
            Assert.False(string.IsNullOrWhiteSpace(issuesCut.Find("[data-testid=issue-form-errors]").TextContent)));
        FindDialog(issuesCut, "Edit issue").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        issuesCut.Find($"[data-testid='delete-issue-{iss.Id}']").Click();
        await WaitForAssertionAsync(issuesCut, () => Assert.NotNull(FindDialog(issuesCut, "Delete Issue")));
        await QualityService.DeleteIssueAsync(iss.Id);
        issuesCut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(issuesCut, () =>
        {
            Assert.Empty(issuesCut.FindAll("[role='dialog']"));
            Assert.Empty(issuesCut.FindAll($"[data-testid='delete-issue-{iss.Id}']"));
        });

        // 3. ReposTab: edit invalid repo URL/branch, edit blank note title, concurrent repo/note delete
        var repo = await ProjectService.CreateRepositoryLinkAsync(tmc.Id, new SaveRepositoryLinkRequest("https://github.com/acme/temp-repo"));
        var note = await ProjectService.CreateNoteAsync(tmc.Id, new SaveProjectNoteRequest("Temp Note", "Body"));
        var reposCut = Render<ReposTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(reposCut, () => Assert.NotEmpty(reposCut.FindAll($"[data-testid='edit-repo-{repo.Id}']")));

        reposCut.Find($"[data-testid='edit-repo-{repo.Id}']").Click();
        await WaitForAssertionAsync(reposCut, () => Assert.NotNull(FindDialog(reposCut, "Edit repository")));
        reposCut.Find("#rp-url").Change("invalid-url");
        reposCut.Find("#rp-br").Change("   ");
        FindDialog(reposCut, "Edit repository").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(reposCut, () =>
            Assert.False(string.IsNullOrWhiteSpace(reposCut.Find("[data-testid=repo-form-errors]").TextContent)));
        FindDialog(reposCut, "Edit repository").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        reposCut.Find($"[data-testid='edit-note-{note.Id}']").Click();
        await WaitForAssertionAsync(reposCut, () => Assert.NotNull(FindDialog(reposCut, "Edit note")));
        reposCut.Find("#nt-t").Change("   ");
        FindDialog(reposCut, "Edit note").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(reposCut, () =>
            Assert.False(string.IsNullOrWhiteSpace(reposCut.Find("[data-testid=note-form-errors]").TextContent)));
        FindDialog(reposCut, "Edit note").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        reposCut.Find($"[data-testid='delete-repo-{repo.Id}']").Click();
        await WaitForAssertionAsync(reposCut, () => Assert.NotNull(FindDialog(reposCut, "Delete Repository Link")));
        await ProjectService.DeleteRepositoryLinkAsync(repo.Id);
        reposCut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(reposCut, () =>
        {
            Assert.Empty(reposCut.FindAll("[role='dialog']"));
            Assert.Empty(reposCut.FindAll($"[data-testid='delete-repo-{repo.Id}']"));
        });

        reposCut.Find($"[data-testid='delete-note-{note.Id}']").Click();
        await WaitForAssertionAsync(reposCut, () => Assert.NotNull(FindDialog(reposCut, "Delete Project Note")));
        await ProjectService.DeleteNoteAsync(note.Id);
        reposCut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(reposCut, () =>
        {
            Assert.Empty(reposCut.FindAll("[role='dialog']"));
            Assert.Empty(reposCut.FindAll($"[data-testid='delete-note-{note.Id}']"));
        });
    }

    // --- 11. HistoryTab Created/Deleted/System diffs & filtered Load more (C2 Gap 9) ---

    [Fact]
    public async Task HistoryTab_RendersCreatedDeletedSystemDiffs_AndFilteredLoadMoreRemainsVisible()
    {
        var tmc = await GetProjectAsync("TMC");

        await using (var db = await DbFactory.CreateDbContextAsync())
        {
            var now = DateTime.UtcNow;
            db.ChangeLogs.Add(new ChangeLog(
                "TaskItem",
                Guid.NewGuid().ToString(),
                AuditAction.Created,
                "{\"title\":{\"old\":null,\"new\":\"BrandNewTask\"}}",
                projectId: tmc.Id,
                actorName: null,
                utcNow: now));
            db.ChangeLogs.Add(new ChangeLog(
                "TaskItem",
                Guid.NewGuid().ToString(),
                AuditAction.Deleted,
                "{\"title\":{\"old\":\"DeletedTask\",\"new\":null}}",
                projectId: tmc.Id,
                actorName: null,
                utcNow: now.AddMinutes(-80)));

            for (var i = 0; i < 49; i++)
            {
                db.ChangeLogs.Add(new ChangeLog(
                    "TaskItem",
                    Guid.NewGuid().ToString(),
                    AuditAction.Updated,
                    "{\"title\":{\"old\":\"A\",\"new\":\"B\"}}",
                    projectId: tmc.Id,
                    actorName: "Batcher",
                    utcNow: now.AddMinutes(-10 - i)));
            }
            await db.SaveChangesAsync();
        }

        var cut = Render<HistoryTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("System", cut.Markup);
            Assert.Contains("BrandNewTask", cut.Markup);
            Assert.Contains("∅", cut.Markup);
        });

        // Filter to Deleted (0 matches in first 50 entries while _entries.Count >= _take -> Load more still visible!)
        cut.Find("[data-testid=history-action-filter]").Change(AuditAction.Deleted.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("No matching history", cut.Find("[data-testid=empty-state]").TextContent);
            Assert.NotEmpty(cut.FindAll("[data-testid=history-load-more-btn]"));
        });

        // Clicking Load more brings in the older Deleted entry
        cut.Find("[data-testid=history-load-more-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("DeletedTask", cut.Markup);
            Assert.Contains("System", cut.Markup);
            Assert.Contains("∅", cut.Markup);
        });
    }
}

public sealed class Tier5AsyncAndConcurrencyTests : BunitContext
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"tasksmanager-bunit-t5-{Guid.NewGuid():N}.db");
    private readonly DelayedProjectServiceDecorator _projectDecorator;
    private readonly GatedWorkflowServiceDecorator _workflowDecorator;

    public Tier5AsyncAndConcurrencyTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddApplication();
        Services.AddInfrastructure($"Data Source={_dbPath}");
        Services.AddScoped<IToastService, ToastService>();

        Services.AddScoped<ProjectService>();
        _projectDecorator = new DelayedProjectServiceDecorator();
        Services.AddScoped<IProjectService>(sp =>
        {
            _projectDecorator.Inner = sp.GetRequiredService<ProjectService>();
            return _projectDecorator;
        });

        Services.AddScoped<WorkflowService>();
        _workflowDecorator = new GatedWorkflowServiceDecorator();
        Services.AddScoped<IWorkflowService>(sp =>
        {
            _workflowDecorator.Inner = sp.GetRequiredService<WorkflowService>();
            return _workflowDecorator;
        });

        var factory = Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        using var db = factory.CreateDbContext();
        db.Database.Migrate();
        DbSeeder.SeedAsync(db).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task ProjectDetail_AsyncWorkspaceVersionReload_PreservesChildTabFiltersAndPagination()
    {
        var projectService = Services.GetRequiredService<IProjectService>();
        var qualityService = Services.GetRequiredService<IQualityService>();
        var nav = Services.GetRequiredService<NavigationManager>();
        var tmc = (await projectService.GetProjectsAsync()).First(p => p.Key == "TMC");

        _projectDecorator.DelayMs = 30;
        nav.NavigateTo($"/projects/{tmc.Id}?tab=tests");

        var cut = Render<AsyncVersionHost>(p => p.Add(x => x.ProjectId, tmc.Id));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=tests-status-filter]")), TimeSpan.FromSeconds(10));

        // 1. Set Failing filter on TestsTab (1 row)
        cut.Find("[data-testid=tests-status-filter]").Change(TestCaseStatus.Failing.ToString());
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("tbody tr")), TimeSpan.FromSeconds(10));

        await qualityService.CreateTestCaseAsync(tmc.Id, new SaveTestCaseRequest("Async Reload Failing TC", "Async.cs", TestCaseStatus.Failing));

        await cut.InvokeAsync(() => cut.Instance.BumpVersion());

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(TestCaseStatus.Failing.ToString(), ((IHtmlSelectElement)cut.Find("[data-testid=tests-status-filter]")).Value);
            Assert.Equal(2, cut.FindAll("tbody tr").Count);
            Assert.Contains("Async Reload Failing TC", cut.Markup);
        }, TimeSpan.FromSeconds(10));

        // 2. Seed >50 history entries, load more to 100, filter by Milestone, bump WorkspaceVersion -> preserved!
        var factory = Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            var baseTime = DateTime.UtcNow.AddMinutes(-120);
            for (var i = 0; i < 65; i++)
            {
                db.ChangeLogs.Add(new ChangeLog(
                    "TaskItem",
                    Guid.NewGuid().ToString(),
                    AuditAction.Updated,
                    "{\"title\":{\"old\":\"X\",\"new\":\"Y\"}}",
                    projectId: tmc.Id,
                    actorName: "Seeder",
                    utcNow: baseTime.AddSeconds(i)));
            }
            await db.SaveChangesAsync();
        }

        cut.Find("[data-tab=history]").Click();
        cut.WaitForAssertion(() => Assert.Equal(50, cut.FindAll(".activity-item").Count), TimeSpan.FromSeconds(10));

        cut.Find("[data-testid=history-load-more-btn]").Click();
        cut.WaitForAssertion(() => Assert.Equal(100, cut.FindAll(".activity-item").Count), TimeSpan.FromSeconds(10));

        cut.Find("[data-testid=history-entity-filter]").Change("Milestone");
        var beforeMilestoneCount = cut.FindAll(".activity-item").Count;

        await projectService.CreateMilestoneAsync(tmc.Id, new SaveMilestoneRequest("Async History Milestone"));
        await cut.InvokeAsync(() => cut.Instance.BumpVersion());

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("Milestone", ((IHtmlSelectElement)cut.Find("[data-testid=history-entity-filter]")).Value);
            Assert.True(cut.FindAll(".activity-item").Count > beforeMilestoneCount);
            Assert.Contains("Async History Milestone", cut.Markup);
        }, TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task WorkflowEditor_DoubleClickSave_EnforcesReentrancyGuard()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _workflowDecorator.CreateGate = gate;

        var cut = Render<WorkflowEditor>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#wf-name")), TimeSpan.FromSeconds(5));
        cut.Find("#wf-name").Change("Guarded Flow");

        var firstClick = cut.InvokeAsync(() => cut.Find("[data-testid=save-workflow-btn]").ClickAsync());
        var secondClick = cut.InvokeAsync(() => cut.Find("[data-testid=save-workflow-btn]").ClickAsync());

        gate.SetResult();
        await Task.WhenAll(firstClick, secondClick);

        Assert.Equal(1, _workflowDecorator.CreateCallCount);
    }

    [Fact]
    public async Task ProjectFormModal_DoubleClickSave_EnforcesReentrancyGuard()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _projectDecorator.CreateGate = gate;

        var cut = Render<ProjectFormModal>(p => p.Add(x => x.IsOpen, true));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#proj-name")), TimeSpan.FromSeconds(5));
        cut.Find("#proj-name").Change("Guarded Project");
        cut.Find("#proj-key").Input("GRP");

        var firstClick = cut.InvokeAsync(() => cut.Find("[data-testid=save-project-btn]").ClickAsync());
        var secondClick = cut.InvokeAsync(() => cut.Find("[data-testid=save-project-btn]").ClickAsync());

        gate.SetResult();
        await Task.WhenAll(firstClick, secondClick);

        Assert.Equal(1, _projectDecorator.CreateCallCount);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            SqliteConnection.ClearAllPools();
            TryDelete(_dbPath);
            TryDelete(_dbPath + "-wal");
            TryDelete(_dbPath + "-shm");
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) { File.Delete(path); } } catch (IOException) { }
    }

    private sealed class AsyncVersionHost : ComponentBase
    {
        [Parameter] public Guid ProjectId { get; set; }
        public int Version { get; private set; }

        public void BumpVersion()
        {
            Version++;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<int>>(0);
            builder.AddAttribute(1, "Name", "WorkspaceVersion");
            builder.AddAttribute(2, "Value", Version);
            builder.AddAttribute(3, "ChildContent", (RenderFragment)(child =>
            {
                child.OpenComponent<ProjectDetail>(0);
                child.AddAttribute(1, nameof(ProjectDetail.Id), ProjectId);
                child.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    private sealed class DelayedProjectServiceDecorator : IProjectService
    {
        public IProjectService Inner { get; set; } = null!;
        public int DelayMs { get; set; }
        public TaskCompletionSource? CreateGate { get; set; }
        public int CreateCallCount { get; private set; }

        public Task<IReadOnlyList<ProjectCardDto>> GetProjectsAsync(string? search = null, ProjectStatus? status = null, bool includeArchived = false, CancellationToken ct = default)
            => Inner.GetProjectsAsync(search, status, includeArchived, ct);

        public async Task<ProjectDetailDto?> GetProjectByIdAsync(Guid projectId, CancellationToken ct = default)
        {
            if (DelayMs > 0) { await Task.Delay(DelayMs, ct); }
            return await Inner.GetProjectByIdAsync(projectId, ct);
        }

        public async Task<ProjectDetailDto> CreateProjectAsync(CreateProjectRequest request, CancellationToken ct = default)
        {
            CreateCallCount++;
            if (CreateGate is not null) { await CreateGate.Task; }
            return await Inner.CreateProjectAsync(request, ct);
        }

        public Task<ProjectDetailDto> UpdateProjectAsync(Guid projectId, UpdateProjectRequest request, CancellationToken ct = default)
            => Inner.UpdateProjectAsync(projectId, request, ct);

        public Task ArchiveProjectAsync(Guid projectId, CancellationToken ct = default) => Inner.ArchiveProjectAsync(projectId, ct);
        public Task RestoreProjectAsync(Guid projectId, ProjectStatus status = ProjectStatus.Active, CancellationToken ct = default) => Inner.RestoreProjectAsync(projectId, status, ct);
        public Task DeleteProjectAsync(Guid projectId, CancellationToken ct = default) => Inner.DeleteProjectAsync(projectId, ct);

        public async Task<ProjectOverviewDto?> GetProjectOverviewAsync(Guid projectId, CancellationToken ct = default)
        {
            if (DelayMs > 0) { await Task.Delay(DelayMs, ct); }
            return await Inner.GetProjectOverviewAsync(projectId, ct);
        }

        public Task<IReadOnlyList<MilestoneDto>> GetMilestonesAsync(Guid projectId, CancellationToken ct = default) => Inner.GetMilestonesAsync(projectId, ct);
        public Task<MilestoneDto> CreateMilestoneAsync(Guid projectId, SaveMilestoneRequest request, CancellationToken ct = default) => Inner.CreateMilestoneAsync(projectId, request, ct);
        public Task<MilestoneDto> UpdateMilestoneAsync(Guid milestoneId, SaveMilestoneRequest request, CancellationToken ct = default) => Inner.UpdateMilestoneAsync(milestoneId, request, ct);
        public Task DeleteMilestoneAsync(Guid milestoneId, CancellationToken ct = default) => Inner.DeleteMilestoneAsync(milestoneId, ct);
        public Task<IReadOnlyList<ProjectNoteDto>> GetNotesAsync(Guid projectId, CancellationToken ct = default) => Inner.GetNotesAsync(projectId, ct);
        public Task<ProjectNoteDto> CreateNoteAsync(Guid projectId, SaveProjectNoteRequest request, CancellationToken ct = default) => Inner.CreateNoteAsync(projectId, request, ct);
        public Task<ProjectNoteDto> UpdateNoteAsync(Guid noteId, SaveProjectNoteRequest request, CancellationToken ct = default) => Inner.UpdateNoteAsync(noteId, request, ct);
        public Task DeleteNoteAsync(Guid noteId, CancellationToken ct = default) => Inner.DeleteNoteAsync(noteId, ct);
        public Task<IReadOnlyList<RepositoryLinkDto>> GetRepositoryLinksAsync(Guid projectId, CancellationToken ct = default) => Inner.GetRepositoryLinksAsync(projectId, ct);
        public Task<RepositoryLinkDto> CreateRepositoryLinkAsync(Guid projectId, SaveRepositoryLinkRequest request, CancellationToken ct = default) => Inner.CreateRepositoryLinkAsync(projectId, request, ct);
        public Task<RepositoryLinkDto> UpdateRepositoryLinkAsync(Guid repoLinkId, SaveRepositoryLinkRequest request, CancellationToken ct = default) => Inner.UpdateRepositoryLinkAsync(repoLinkId, request, ct);
        public Task DeleteRepositoryLinkAsync(Guid repoLinkId, CancellationToken ct = default) => Inner.DeleteRepositoryLinkAsync(repoLinkId, ct);
    }

    private sealed class GatedWorkflowServiceDecorator : IWorkflowService
    {
        public IWorkflowService Inner { get; set; } = null!;
        public TaskCompletionSource? CreateGate { get; set; }
        public int CreateCallCount { get; private set; }

        public Task<IReadOnlyList<WorkflowSummaryDto>> GetWorkflowsAsync(CancellationToken ct = default) => Inner.GetWorkflowsAsync(ct);
        public Task<WorkflowDetailDto?> GetWorkflowByIdAsync(Guid workflowId, CancellationToken ct = default) => Inner.GetWorkflowByIdAsync(workflowId, ct);

        public async Task<WorkflowDetailDto> CreateWorkflowAsync(SaveWorkflowRequest request, CancellationToken ct = default)
        {
            CreateCallCount++;
            if (CreateGate is not null) { await CreateGate.Task; }
            return await Inner.CreateWorkflowAsync(request, ct);
        }

        public Task<WorkflowDetailDto> UpdateWorkflowAsync(Guid workflowId, SaveWorkflowRequest request, CancellationToken ct = default) => Inner.UpdateWorkflowAsync(workflowId, request, ct);
        public Task DeleteWorkflowAsync(Guid workflowId, CancellationToken ct = default) => Inner.DeleteWorkflowAsync(workflowId, ct);
        public Task<WorkflowStageDto> AddStageAsync(Guid workflowId, SaveWorkflowStageRequest request, CancellationToken ct = default) => Inner.AddStageAsync(workflowId, request, ct);
        public Task<WorkflowStageDto> UpdateStageAsync(Guid stageId, SaveWorkflowStageRequest request, CancellationToken ct = default) => Inner.UpdateStageAsync(stageId, request, ct);
        public Task RemoveStageAsync(Guid stageId, CancellationToken ct = default) => Inner.RemoveStageAsync(stageId, ct);
        public Task SetTransitionAsync(Guid workflowId, Guid fromStageId, Guid toStageId, bool allowed, string? name = null, CancellationToken ct = default) => Inner.SetTransitionAsync(workflowId, fromStageId, toStageId, allowed, name, ct);
        public Task<WorkflowDetailDto> CloneWorkflowAsync(Guid workflowId, string? newName = null, CancellationToken ct = default) => Inner.CloneWorkflowAsync(workflowId, newName, ct);
        public Task<string> ExportWorkflowJsonAsync(Guid workflowId, CancellationToken ct = default) => Inner.ExportWorkflowJsonAsync(workflowId, ct);
        public WorkflowValidationResult ValidateImportJson(string json) => Inner.ValidateImportJson(json);
        public Task<WorkflowDetailDto> ImportWorkflowJsonAsync(string json, string? overrideName = null, CancellationToken ct = default) => Inner.ImportWorkflowJsonAsync(json, overrideName, ct);
    }
}
