using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using TasksManager.Application.DTOs;
using TasksManager.Domain.Enums;
using TasksManager.Web.Components.Layout;
using TasksManager.Web.Components.Pages;

namespace TasksManager.Web.Tests;

public class CrossFeatureAndE2ETests : M4TestBase
{
    // --- Tier 3: Cross-Feature Combinations ---

    [Fact]
    public async Task Tier3_CreateMilestoneOnOverview_AssignInTaskDrawer_VisibleOnTimeline()
    {
        var tmc = await GetProjectAsync("TMC");
        var t7 = await GetTaskByTitleAsync(tmc.Id, "Docker Compose Production Hardening");
        var cut = RenderProjectDetail(tmc.Id, tab: "overview");

        // 1. Create dated milestone on Overview
        cut.Find("[data-testid=new-milestone-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Milestone")));
        cut.Find("#ms-name").Input("M3 Cross-Feature Gate");
        cut.Find("#ms-due").Change(DateTime.UtcNow.Date.AddDays(12).ToString("yyyy-MM-dd"));
        cut.Find("[data-testid=save-milestone-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("M3 Cross-Feature Gate", cut.Markup);
        });
        var ms = await GetMilestoneByNameAsync(tmc.Id, "M3 Cross-Feature Gate");

        // 2. Switch to Tasks tab -> open unscheduled task t7 -> schedule + assign milestone
        cut.Find("[data-tab=tasks]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t7.Id}']")));

        cut.Find($"[data-testid='task-card-{t7.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));

        var start = DateTime.UtcNow.Date.AddDays(2).ToString("yyyy-MM-dd");
        var due = DateTime.UtcNow.Date.AddDays(8).ToString("yyyy-MM-dd");
        cut.Find("#td-start").Change(start);
        cut.Find("#td-due").Change(due);
        cut.Find("#td-ms").Change(ms.Id.ToString());
        cut.Find("[data-testid=save-task-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("M3 Cross-Feature Gate", cut.Find("#td-ms").TextContent);
        });
        cut.Find("[data-testid=modal-close]").Click();

        // 3. Switch to Timeline tab -> verify milestone marker and newly scheduled task bar
        cut.Find("[data-tab=timeline]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(8, cut.FindAll(".gantt-bar").Count);
            Assert.Contains("Docker Compose Production Hardening", cut.Markup);
            Assert.Equal(3, cut.FindAll(".gantt-milestone").Count);
            Assert.Contains("M3 Cross-Feature Gate", cut.Markup);
        });
    }

    [Fact]
    public async Task Tier3_LinkTaskToTestCaseAndIssue_VerifyChangeLogInHistoryTab()
    {
        var tmc = await GetProjectAsync("TMC");
        var t7 = await GetTaskByTitleAsync(tmc.Id, "Docker Compose Production Hardening");
        var cut = RenderProjectDetail(tmc.Id, tab: "tests");

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-test-btn]")));
        cut.Find("[data-testid=new-test-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New test case")));
        cut.Find("#tc-name").Change("Compose port mapping test");
        cut.Find("#tc-target").Change("docker-compose.yml");
        cut.Find("#tc-task").Change(t7.Id.ToString());
        FindDialog(cut, "New test case").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () => Assert.Contains("Compose port mapping test", cut.Markup));

        cut.Find("[data-tab=issues]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-issue-btn]")));
        cut.Find("[data-testid=new-issue-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New issue")));
        cut.Find("#is-title").Change("Volume mount permission issue");
        cut.Find("#is-sev").Change(IssueSeverity.Error.ToString());
        cut.Find("#is-task").Change(t7.Id.ToString());
        FindDialog(cut, "New issue").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () => Assert.Contains("Volume mount permission issue", cut.Markup));

        cut.Find("[data-tab=history]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("TestCase", cut.Markup);
            Assert.Contains("IssueEntry", cut.Markup);
            Assert.Contains("Created", cut.Markup);
            Assert.Contains("Compose port mapping test", cut.Markup);
            Assert.Contains("Volume mount permission issue", cut.Markup);
            Assert.Contains(t7.Id.ToString(), cut.Markup);
        });
    }

    [Fact]
    public async Task Tier3_EditWorkflowInWorkflowTab_UpdatesOverviewStageBreakdownAndBoardColumns()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id, tab: "workflow");

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=edit-workflow-btn]")));
        cut.Find("[data-testid=edit-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-stage-btn]")));

        cut.Find("[data-testid=add-stage-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Equal(6, cut.FindAll("[data-testid=stage-row]").Count));
        cut.FindAll("[data-testid=stage-row]")[^1].QuerySelector("input[aria-label='Stage name']")!.Change("Security Audit");
        cut.Find("[data-testid=save-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=workflow-editor]"));
            Assert.Contains("Security Audit", cut.Markup);
        });

        cut.Find("[data-tab=overview]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            var stageRows = cut.FindAll(".grid-2 > .card:first-child .card-raised");
            Assert.Equal(6, stageRows.Count);
            Assert.Contains("Security Audit", stageRows[^1].TextContent);
        });

        cut.Find("[data-tab=tasks]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(6, cut.FindAll(".kanban-col").Count);
            Assert.Contains("Security Audit", cut.Find(".kanban").TextContent);
        });
    }

    [Fact]
    public async Task Tier3_MainLayoutAndTopBar_QuickCreateTaskSyncsWorkspaceVersionAndSearchNavigates()
    {
        var tmc = await GetProjectAsync("TMC");
        NavManager.NavigateTo($"/projects/{tmc.Id}?tab=tasks");

        var cut = Render<MainLayout>(p => p.Add(m => m.Body, (RenderFragment)(b =>
        {
            b.OpenComponent<ProjectDetail>(0);
            b.AddAttribute(1, nameof(ProjectDetail.Id), tmc.Id);
            b.CloseComponent();
        })));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=tasks-tab]")));

        // 1. TopBar global search finds task & navigates to ?tab=tasks
        cut.Find("[data-testid=global-search-input]").Input("AuditInterceptor");
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=search-results]")));
        cut.Find("[data-testid=search-results] button.search-hit").Click();
        Assert.Contains($"/projects/{tmc.Id}?tab=tasks", NavManager.Uri);

        // 2. Quick Create Task increments WorkspaceVersion -> ProjectDetail reloads TasksTab
        cut.Find("[data-testid=quick-create-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=quick-new-task]")));
        cut.Find("[data-testid=quick-new-task]").Click();

        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Quick Create Task")));
        cut.Find("#qt-project").Change(tmc.Id.ToString());
        cut.Find("#qt-title").Change("TopBar Quick Synced Task");
        FindDialog(cut, "Quick Create Task").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("TopBar Quick Synced Task", cut.Markup);
            Assert.Contains($"/projects/{tmc.Id}?tab=tasks", NavManager.Uri);
        });
    }

    [Fact]
    public async Task Tier3_TopBarSearchHits_NavigateForProjectPersonAndIssue()
    {
        var tmc = await GetProjectAsync("TMC");
        var cp2 = await GetProjectAsync("CP2");
        NavManager.NavigateTo($"/projects/{tmc.Id}?tab=overview");

        var cut = Render<MainLayout>(p => p.Add(m => m.Body, (RenderFragment)(b =>
        {
            b.OpenComponent<ProjectDetail>(0);
            b.AddAttribute(1, nameof(ProjectDetail.Id), tmc.Id);
            b.CloseComponent();
        })));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll(".kpi-grid")));

        // 1. Project search hit -> /projects/{cp2.Id}
        cut.Find("[data-testid=global-search-input]").Input("Client Portal");
        await WaitForAssertionAsync(cut, () => Assert.Contains("Client Portal v2", cut.Find("[data-testid=search-results]").TextContent));
        cut.FindAll("[data-testid=search-results] button.search-hit").First(b => b.TextContent.Contains("Client Portal v2")).Click();
        Assert.EndsWith($"/projects/{cp2.Id}", NavManager.Uri);

        // 2. Person search hit -> /people
        cut.Find("[data-testid=global-search-input]").Input("Elena Vance");
        await WaitForAssertionAsync(cut, () => Assert.Contains("Elena Vance", cut.Find("[data-testid=search-results]").TextContent));
        cut.FindAll("[data-testid=search-results] button.search-hit").First(b => b.TextContent.Contains("Elena Vance")).Click();
        Assert.EndsWith("/people", NavManager.Uri);

        // 3. Issue search hit -> /issues
        cut.Find("[data-testid=global-search-input]").Input("SQLite decimal");
        await WaitForAssertionAsync(cut, () => Assert.Contains("SQLite decimal SUM", cut.Find("[data-testid=search-results]").TextContent));
        cut.FindAll("[data-testid=search-results] button.search-hit").First(b => b.TextContent.Contains("SQLite decimal SUM")).Click();
        Assert.EndsWith("/issues", NavManager.Uri);
    }

    [Fact]
    public async Task Tier3_WorkspaceVersionSync_PropagatesToTimelineTabAndHistoryTab()
    {
        var tmc = await GetProjectAsync("TMC");
        NavManager.NavigateTo($"/projects/{tmc.Id}?tab=timeline");

        var cut = Render<VersionSyncHost>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.Equal(7, cut.FindAll(".gantt-bar").Count));

        var now = DateTime.UtcNow.Date;
        await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest(
            "WorkspaceVersion Timeline Task",
            StartDate: now.AddDays(1),
            DueDate: now.AddDays(5)));

        await cut.InvokeAsync(() => cut.Instance.BumpVersion());

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(8, cut.FindAll(".gantt-bar").Count);
            Assert.Contains("WorkspaceVersion Timeline Task", cut.Markup);
        });

        // Switch to HistoryTab and bump WorkspaceVersion after an external mutation -> HistoryTab reloads
        cut.Find("[data-tab=history]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=history-tab]")));

        await ProjectService.CreateNoteAsync(tmc.Id, new SaveProjectNoteRequest("WorkspaceVersion Sync Note", "Synced"));
        await cut.InvokeAsync(() => cut.Instance.BumpVersion());

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("ProjectNote", cut.Markup);
            Assert.Contains("WorkspaceVersion Sync Note", cut.Markup);
        });
    }

    private sealed class VersionSyncHost : ComponentBase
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

    // --- Tier 4: Real-World End-to-End Application Scenarios ---

    [Fact]
    public async Task Tier4_Scenario1_SprintKickoffAndStaffing_EndToEnd()
    {
        var tmc = await GetProjectAsync("TMC");
        var alex = await PeopleService.CreatePersonAsync(new SavePersonRequest("Alex Rivera", Title: "SRE"));
        var role = await GetRoleByNameAsync("Backend Engineer");
        var retainer = await GetResourceByNameAsync("External Design Retainer");
        var cut = RenderProjectDetail(tmc.Id, tab: "overview");

        // 1. Create Milestone on Overview
        cut.Find("[data-testid=new-milestone-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Milestone")));
        cut.Find("#ms-name").Input("Sprint 4 Kickoff");
        cut.Find("#ms-due").Change(DateTime.UtcNow.Date.AddDays(14).ToString("yyyy-MM-dd"));
        cut.Find("[data-testid=save-milestone-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        var sprintMs = await GetMilestoneByNameAsync(tmc.Id, "Sprint 4 Kickoff");

        // 2. Add Member & adjust allocation on PeopleTab
        cut.Find("[data-tab=people]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-member-btn]")));
        cut.Find("[data-testid=add-member-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add member")));
        cut.Find("#pm-person").Change(alex.Id.ToString());
        cut.Find("#pm-role").Change(role.Id.ToString());
        cut.Find("#pm-alloc").Change("60");
        FindDialog(cut, "Add member").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Alex Rivera", cut.Markup));

        // 3. Allocate resource on ResourcesTab
        cut.Find("[data-tab=resources]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=allocate-resource-btn]")));
        cut.Find("[data-testid=allocate-resource-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Allocate resource")));
        cut.Find("#ra-res").Change(retainer.Id.ToString());
        cut.Find("#ra-amt").Change("20");
        FindDialog(cut, "Allocate resource").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("External Design Retainer", cut.Markup));

        // 4. Create scheduled task assigned to Alex + Sprint 4 Kickoff on TasksTab
        cut.Find("[data-tab=tasks]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-task-btn]")));
        cut.Find("[data-testid=new-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Task")));
        cut.Find("#nt-title").Input("Configure Zero-Downtime Rollout");
        cut.Find("#nt-assignee").Change(alex.Id.ToString());
        cut.Find("#nt-ms").Change(sprintMs.Id.ToString());
        cut.Find("#nt-start").Change(DateTime.UtcNow.Date.AddDays(1).ToString("yyyy-MM-dd"));
        cut.Find("#nt-due").Change(DateTime.UtcNow.Date.AddDays(9).ToString("yyyy-MM-dd"));
        cut.Find("[data-testid=create-task-submit]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Configure Zero-Downtime Rollout", cut.Markup));

        // 5. Verify on TimelineTab
        cut.Find("[data-tab=timeline]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Configure Zero-Downtime Rollout", cut.Markup);
            Assert.Contains("Sprint 4 Kickoff", cut.Markup);
            Assert.Equal(8, cut.FindAll(".gantt-bar").Count);
        });
    }

    [Fact]
    public async Task Tier4_Scenario2_TaskDeliveryAndCollaborationLifecycle_EndToEnd()
    {
        var tmc = await GetProjectAsync("TMC");
        var inProgress = await GetStageByNameAsync(tmc.WorkflowId, "In Progress");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var cut = RenderProjectDetail(tmc.Id, tab: "tasks");

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t5.Id}']")));

        // 1. DnD To Do -> In Progress
        DragAndDrop(
            cut.Find($"[data-testid='task-card-{t5.Id}']"),
            cut.Find($"[data-testid='board-col-{inProgress.Id}']"));
        await WaitForAssertionAsync(cut, () => Assert.Contains("at-wip", cut.Find($"[data-testid='board-col-{inProgress.Id}']").ClassList));

        // 2. Open TaskDrawer: edit details, add subtask, log time, add & edit comment, transition In Progress -> Review -> Done
        cut.Find($"[data-testid='task-card-{t5.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));

        cut.Find("#td-title").Input("Write Workflow JSON Round-Trip Tests Complete");
        cut.Find("[data-testid=save-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Write Workflow JSON Round-Trip Tests Complete", cut.Find(".modal-title").TextContent));

        cut.Find("[data-testid=new-subtask-input]").Input("Assert schema v1 compatibility");
        cut.Find("[data-testid=add-subtask-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Single(cut.FindAll("[data-testid=subtask-item]")));

        cut.Find("[data-testid=time-hours-input]").Change("3");
        cut.Find("[data-testid=log-time-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Time (3h logged)", cut.Markup));

        cut.Find("[data-testid=comment-input]").Input("Ready for review");
        cut.Find("[data-testid=add-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Ready for review", cut.Markup));

        cut.FindAll("[data-testid=edit-comment-btn]")[^1].Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=edit-comment-input]")));
        cut.Find("[data-testid=edit-comment-input]").Input("Ready for review (updated)");
        cut.Find("[data-testid=save-comment-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Ready for review (updated)", cut.Markup);
            Assert.Contains("(edited)", cut.Markup);
        });

        var commentedTask = await TaskService.GetTaskDetailAsync(t5.Id);
        Assert.Contains(commentedTask!.Comments, c => c.Body == "Ready for review (updated)" && c.UpdatedAt.HasValue);

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Request Review").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Review", cut.Find(".modal-subtitle").TextContent));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Approve").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Done", cut.Find(".modal-subtitle").TextContent));

        cut.Find("[data-testid=modal-close]").Click();

        // 3. Verify Overview KPIs updated (Done increased, subtask added -> 2/10 done, Logged hours 25.5 + 3 = 28.5h)
        cut.Find("[data-tab=overview]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("2 / 10 tasks done", cut.Markup);
            Assert.Contains("28.5h", cut.Markup);
        });

        // 4. Verify HistoryTab contains TaskItem / TimeEntry / Comment entries
        cut.Find("[data-tab=history]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("TaskItem", cut.Markup);
            Assert.Contains("TimeEntry", cut.Markup);
            Assert.Contains("Comment", cut.Markup);
        });
    }

    [Fact]
    public async Task Tier4_Scenario3_QualityGateLoop_EndToEnd()
    {
        var tmc = await GetProjectAsync("TMC");
        var toDo = await GetStageByNameAsync(tmc.WorkflowId, "To Do");
        var cut = RenderProjectDetail(tmc.Id, tab: "tasks");

        // 1. Create a task
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-task-btn]")));
        cut.Find("[data-testid=new-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Task")));
        cut.Find("#nt-title").Input("Fix Auth Token Expiry");
        cut.Find("#nt-stage").Change(toDo.Id.ToString());
        cut.Find("[data-testid=create-task-submit]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Fix Auth Token Expiry", cut.Markup));
        var task = await GetTaskByTitleAsync(tmc.Id, "Fix Auth Token Expiry");

        // 2. Link failing TestCase in TestsTab
        cut.Find("[data-tab=tests]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-test-btn]")));
        cut.Find("[data-testid=new-test-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New test case")));
        cut.Find("#tc-name").Change("Token refresh rejects expired clock");
        cut.Find("#tc-target").Change("AuthTokenService");
        cut.Find("#tc-status").Change(TestCaseStatus.Failing.ToString());
        cut.Find("#tc-task").Change(task.Id.ToString());
        FindDialog(cut, "New test case").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Token refresh rejects expired clock", cut.Markup));
        var tc = (await QualityService.GetTestCasesAsync(tmc.Id)).Single(x => x.Name == "Token refresh rejects expired clock");

        // 3. Log Critical Open IssueEntry in IssuesTab
        cut.Find("[data-tab=issues]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-issue-btn]")));
        cut.Find("[data-testid=new-issue-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New issue")));
        cut.Find("#is-title").Change("Expired token accepted within 5m skew");
        cut.Find("#is-sev").Change(IssueSeverity.Critical.ToString());
        cut.Find("#is-task").Change(task.Id.ToString());
        FindDialog(cut, "New issue").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Expired token accepted within 5m skew", cut.Markup));
        var issue = (await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id)))
            .Single(x => x.Title == "Expired token accepted within 5m skew");

        // 4. Transition task To Do -> In Progress -> Review -> Done
        cut.Find("[data-tab=tasks]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{task.Id}']")));
        cut.Find($"[data-testid='task-card-{task.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=task-drawer]")));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Start Work").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("In Progress", cut.Find(".modal-subtitle").TextContent));
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Request Review").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Review", cut.Find(".modal-subtitle").TextContent));
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Approve").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Done", cut.Find(".modal-subtitle").TextContent));
        cut.Find("[data-testid=modal-close]").Click();

        // 5. Mark test Passing & resolve issue
        cut.Find("[data-tab=tests]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='test-status-{tc.Id}']")));
        cut.Find($"[data-testid='test-status-{tc.Id}']").Change(TestCaseStatus.Passing.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Contains("Passing: 2", cut.Find("[data-testid=tests-status-summary]").TextContent));

        cut.Find("[data-tab=issues]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='issue-status-{issue.Id}']")));
        cut.Find($"[data-testid='issue-status-{issue.Id}']").Change(IssueStatus.Resolved.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Contains("Resolved ", cut.Markup));

        var resolvedIssue = (await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id))).Single(x => x.Id == issue.Id);
        Assert.NotNull(resolvedIssue.ResolvedAt);

        // 6. Verify HistoryTab recorded the lifecycle
        cut.Find("[data-tab=history]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("TestCase", cut.Markup);
            Assert.Contains("IssueEntry", cut.Markup);
            Assert.Contains("TaskItem", cut.Markup);
        });
    }

    [Fact]
    public async Task Tier4_Scenario4_WorkflowCustomizationOnFreshProject_EndToEnd()
    {
        var sharedWf = await GetWorkflowByNameAsync("Software Delivery");
        var fresh = await ProjectService.CreateProjectAsync(new CreateProjectRequest("FreshApp", "FRP", sharedWf.Id));
        var cut = RenderProjectDetail(fresh.Id, tab: "workflow");

        // 1. Clone & Assign shared workflow
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=clone-assign-workflow-btn]")));
        cut.Find("[data-testid=clone-assign-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=shared-workflow-warning]"));
            Assert.Contains("Software Delivery (FRP)", cut.Markup);
        });

        // 2. Edit cloned workflow inline -> add "UAT" stage + transition
        cut.Find("[data-testid=edit-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-stage-btn]")));
        cut.Find("[data-testid=add-stage-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Equal(6, cut.FindAll("[data-testid=stage-row]").Count));
        cut.FindAll("[data-testid=stage-row]")[^1].QuerySelector("input[aria-label='Stage name']")!.Change("UAT");
        cut.Find("input[aria-label='Allow transition from Review to UAT']").Change(true);
        cut.Find("[data-testid=save-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=workflow-editor]")));

        // 3. Verify Overview StageBreakdown & TasksTab Board columns
        cut.Find("[data-tab=overview]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(6, cut.FindAll(".grid-2 > .card:first-child .card-raised").Count);
            Assert.Contains("UAT", cut.Markup);
        });

        cut.Find("[data-tab=tasks]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(6, cut.FindAll(".kanban-col").Count);
            Assert.Contains("UAT", cut.Find(".kanban").TextContent);
        });
    }

    [Fact]
    public async Task Tier4_Scenario5_ProjectMaintenanceAndOffboarding_EndToEnd()
    {
        var tmc = await GetProjectAsync("TMC");
        var marcus = (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.PersonName == "Marcus Chen");
        var t2 = await GetTaskByTitleAsync(tmc.Id, "Implement EF Core AuditInterceptor");
        var cut = RenderProjectDetail(tmc.Id, tab: "overview");

        // 1. Archive & Restore project
        cut.Find("[data-testid=archive-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Archive TMC")));
        cut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=restore-project-btn]")));

        cut.Find("[data-testid=restore-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Restore TMC")));
        cut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=archive-project-btn]")));

        // 2. Add Repository link & Note in ReposTab
        cut.Find("[data-tab=repos]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-repo-btn]")));
        cut.Find("[data-testid=add-repo-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add repository")));
        cut.Find("#rp-url").Change("https://github.com/acme/tmc-handbook");
        FindDialog(cut, "Add repository").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("https://github.com/acme/tmc-handbook", cut.Markup));

        cut.Find("[data-testid=add-note-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add note")));
        cut.Find("#nt-t").Change("Offboarding Checklist");
        cut.Find("#nt-b").Change("Transfer open tasks and archive credentials.");
        FindDialog(cut, "Add note").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Offboarding Checklist", cut.Markup));

        // 3. Offboard Marcus Chen in PeopleTab & verify Show left members toggle
        cut.Find("[data-tab=people]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='leave-member-{marcus.Id}']")));
        cut.Find($"[data-testid='leave-member-{marcus.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Mark Member as Left")));
        cut.Find("[data-testid=confirm-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll($"[data-testid='leave-member-{marcus.Id}']")));

        cut.Find("[data-testid=people-include-left]").Change(false);
        await WaitForAssertionAsync(cut, () => Assert.DoesNotContain("Marcus Chen", cut.Markup));

        // 4. Open Marcus's task (t2) in TaskDrawer -> verify "Marcus Chen (inactive)" preserved on open & save
        cut.Find("[data-tab=tasks]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{t2.Id}']")));
        cut.Find($"[data-testid='task-card-{t2.Id}']").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Marcus Chen (inactive)", cut.Find("#td-assignee").TextContent);
            Assert.Equal(marcus.PersonId.ToString(), cut.Find("#td-assignee").GetAttribute("value"));
        });

        cut.Find("#td-title").Input("Implement EF Core AuditInterceptor (Handover)");
        cut.Find("[data-testid=save-task-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("Implement EF Core AuditInterceptor (Handover)", cut.Find(".modal-title").TextContent));

        var persistedTask = await TaskService.GetTaskDetailAsync(t2.Id);
        Assert.Equal(marcus.PersonId, persistedTask!.AssigneeId);
    }
}
