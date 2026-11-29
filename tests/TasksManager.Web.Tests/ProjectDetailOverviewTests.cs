using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using TasksManager.Application.DTOs;
using TasksManager.Domain.Enums;
using TasksManager.Web.Components.Pages;
using TasksManager.Web.Components.ProjectTabs;

namespace TasksManager.Web.Tests;

public class ProjectDetailOverviewTests : M4TestBase
{
    [Fact]
    public async Task ProjectDetail_SwitchingAll10Tabs_UpdatesActiveTabUriAndContent()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id);

        var tabExpectations = new (string TabKey, string MarkerSelector)[]
        {
            ("tasks", "[data-testid=tasks-tab]"),
            ("timeline", "[data-testid=timeline-tab]"),
            ("people", "[data-testid=people-tab]"),
            ("resources", "[data-testid=resources-tab]"),
            ("workflow", "[data-testid=workflow-tab]"),
            ("repos", "[data-testid=repos-tab]"),
            ("tests", "[data-testid=tests-tab]"),
            ("issues", "[data-testid=issues-tab]"),
            ("history", "[data-testid=history-tab]"),
            ("overview", ".kpi-grid")
        };

        foreach (var (tabKey, markerSelector) in tabExpectations)
        {
            cut.Find($"[data-tab={tabKey}]").Click();

            await WaitForAssertionAsync(cut, () =>
            {
                Assert.Contains("active", cut.Find($"[data-tab={tabKey}]").ClassList);
                Assert.True(cut.Find($"[data-tab={tabKey}]").HasAttribute("aria-selected"));
                Assert.Contains($"?tab={tabKey}", NavManager.Uri);
                Assert.NotEmpty(cut.FindAll(markerSelector));
            });
        }
    }

    [Theory]
    [InlineData("board", "tasks", "[data-testid=view-board-btn].on")]
    [InlineData("list", "tasks", "[data-testid=view-list-btn].on")]
    [InlineData("team", "people", "[data-testid=people-tab]")]
    public async Task ProjectDetail_QueryAliases_MapBoardListAndTeamCorrectly(
        string queryAlias,
        string expectedTabKey,
        string expectedMarkerSelector)
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id, tab: queryAlias);

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("active", cut.Find($"[data-tab={expectedTabKey}]").ClassList);
            Assert.NotEmpty(cut.FindAll(expectedMarkerSelector));
        });
    }

    [Fact]
    public async Task ProjectDetail_NavigateToWhileMounted_SwitchesListToBoardAndOverviewToTasksResetsToBoard()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id, tab: "list");

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll("[data-testid=tasks-list-table]"));
            Assert.Contains("on", cut.Find("[data-testid=view-list-btn]").ClassList);
        });

        await cut.InvokeAsync(() => NavManager.NavigateTo($"/projects/{tmc.Id}?tab=board"));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("on", cut.Find("[data-testid=view-board-btn]").ClassList);
            Assert.NotEmpty(cut.FindAll(".kanban"));
            Assert.Empty(cut.FindAll("[data-testid=tasks-list-table]"));
        });

        // Switch to list via NavigateTo, then Overview -> Tasks must reset to Board
        await cut.InvokeAsync(() => NavManager.NavigateTo($"/projects/{tmc.Id}?tab=list"));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=tasks-list-table]")));

        cut.Find("[data-tab=overview]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll(".kpi-grid")));

        cut.Find("[data-tab=tasks]").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("on", cut.Find("[data-testid=view-board-btn]").ClassList);
            Assert.NotEmpty(cut.FindAll(".kanban"));
            Assert.Empty(cut.FindAll("[data-testid=tasks-list-table]"));
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nonexistent-tab")]
    public async Task ProjectDetail_BlankOrUnknownTabQuery_FallsBackToOverview(string? tab)
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id, tab: tab);

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("active", cut.Find("[data-tab=overview]").ClassList);
            Assert.NotEmpty(cut.FindAll(".kpi-grid"));
            Assert.Contains("Stage Breakdown", cut.Markup);
        });
    }

    [Fact]
    public async Task ProjectDetail_UnknownProjectId_RendersEmptyState()
    {
        var cut = RenderProjectDetail(Guid.NewGuid());

        await WaitForAssertionAsync(cut, () =>
        {
            var empty = cut.Find("[data-testid=empty-state]");
            Assert.Contains("Project not found", empty.TextContent);
            Assert.NotEmpty(cut.FindAll("[data-testid=empty-state-action]"));
        });
    }

    [Fact]
    public async Task ProjectDetail_Overview_RendersKpisAndOrderedStageBreakdown()
    {
        var tmc = await GetProjectAsync("TMC");
        var overview = await ProjectService.GetProjectOverviewAsync(tmc.Id);
        Assert.NotNull(overview);

        var cut = RenderProjectDetail(tmc.Id, tab: "overview");

        await WaitForAssertionAsync(cut, () =>
        {
            var metricCards = cut.FindAll(".metric-card");
            Assert.Equal(4, metricCards.Count);
            Assert.Contains($"{overview.ProgressPercent}%", metricCards[0].TextContent);
            Assert.Contains($"{overview.OverdueTaskCount}", metricCards[1].TextContent);
            Assert.Contains($"{overview.TotalLoggedHours:0.#}h", metricCards[2].TextContent);
            Assert.Contains($"{overview.ActiveMemberCount} members", metricCards[3].TextContent);

            var stageRows = cut.FindAll(".grid-2 > .card:first-child .card-raised");
            Assert.Equal(5, stageRows.Count);
            Assert.Contains("Backlog", stageRows[0].TextContent);
            Assert.Contains("2 task(s)", stageRows[0].TextContent);
            Assert.DoesNotContain("WIP", stageRows[0].TextContent);
            Assert.Contains("To Do", stageRows[1].TextContent);
            Assert.Contains("3 task(s)", stageRows[1].TextContent);
            Assert.Contains("WIP 6", stageRows[1].TextContent);
            Assert.Contains("In Progress", stageRows[2].TextContent);
            Assert.Contains("2 task(s)", stageRows[2].TextContent);
            Assert.Contains("WIP 3", stageRows[2].TextContent);
            Assert.Contains("Review", stageRows[3].TextContent);
            Assert.Contains("1 task(s)", stageRows[3].TextContent);
            Assert.Contains("WIP 2", stageRows[3].TextContent);
            Assert.Contains("Done", stageRows[4].TextContent);
            Assert.Contains("1 task(s)", stageRows[4].TextContent);
            Assert.DoesNotContain("WIP", stageRows[4].TextContent);
        });
    }

    [Fact]
    public async Task ProjectDetail_WorkspaceVersionChange_PropagatesRefreshTokenToChildTab()
    {
        var tmc = await GetProjectAsync("TMC");
        NavManager.NavigateTo($"/projects/{tmc.Id}?tab=tasks");

        var cut = Render<WorkspaceVersionHost>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=tasks-tab]")));

        var created = await TaskService.CreateTaskAsync(tmc.Id, new CreateTaskRequest("Synced External Task"));

        await cut.InvokeAsync(() => cut.Instance.BumpVersion());

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll($"[data-testid='task-card-{created.Id}']"));
            Assert.Contains("Synced External Task", cut.Markup);
        });
    }

    private sealed class WorkspaceVersionHost : ComponentBase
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

    [Fact]
    public void ProjectUi_SafeColor_ValidatesHexAndFallsBackOnUnsafeValues()
    {
        Assert.Equal("#22d3ee", ProjectUi.SafeColor(" #22d3ee "));
        Assert.Equal("#abc", ProjectUi.SafeColor("#abc"));
        Assert.Equal("#8b5cf6", ProjectUi.SafeColor(null));
        Assert.Equal("#8b5cf6", ProjectUi.SafeColor("javascript:alert(1)"));
        Assert.Equal("#8b5cf6", ProjectUi.SafeColor("#zzzzzz"));
    }

    [Fact]
    public async Task ProjectDetail_HeaderAccentStripe_RendersSafeProjectColor()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id);

        var stripe = cut.Find(".card-accent-stripe");
        Assert.Contains("#8b5cf6", stripe.GetAttribute("style"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ProjectDetail_EditProject_UpdatesMetadataStatusColorDatesAndPersistsToSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id);

        cut.Find("[data-testid=edit-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#proj-name")));

        cut.Find("#proj-name").Change("TasksManager Core Updated");
        cut.Find("#proj-desc").Change("Updated project description");
        cut.Find("#proj-status").Change(ProjectStatus.OnHold.ToString());
        cut.Find("#proj-color").Change("#22d3ee");
        cut.Find("#proj-start").Change("2026-01-10");
        cut.Find("#proj-due").Change("2026-12-20");
        cut.Find("[data-testid=save-project-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog'][aria-label='Edit Project: TMC']"));
            Assert.Equal("TasksManager Core Updated", cut.Find("h1.page-title").TextContent.Trim());
            Assert.Contains("Updated project description", cut.Find(".page-subtitle").TextContent);
            Assert.Contains("OnHold", cut.Markup);
            Assert.Contains("#22d3ee", cut.Find(".card-accent-stripe").GetAttribute("style"), StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Start: 2026-01-10", cut.Markup);
            Assert.Contains("Due: 2026-12-20", cut.Markup);
        });

        var persisted = await ProjectService.GetProjectByIdAsync(tmc.Id);
        Assert.NotNull(persisted);
        Assert.Equal("TasksManager Core Updated", persisted.Name);
        Assert.Equal("Updated project description", persisted.Description);
        Assert.Equal(ProjectStatus.OnHold, persisted.Status);
        Assert.Equal("#22d3ee", persisted.Color, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(new DateTime(2026, 1, 10), persisted.StartDate?.Date);
        Assert.Equal(new DateTime(2026, 12, 20), persisted.DueDate?.Date);
    }

    [Fact]
    public async Task ProjectDetail_EditProject_DuplicateKey_ShowsSpecificErrorAndDoesNotSave()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id);

        cut.Find("[data-testid=edit-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#proj-key")));

        cut.Find("#proj-key").Input("CP2");
        cut.Find("[data-testid=save-project-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=project-form-errors]").TextContent;
            Assert.Contains("CP2", err);
            Assert.Contains("already exists", err, StringComparison.OrdinalIgnoreCase);
        });

        var persisted = await ProjectService.GetProjectByIdAsync(tmc.Id);
        Assert.NotNull(persisted);
        Assert.Equal("TMC", persisted.Key);
    }

    [Fact]
    public async Task ProjectDetail_EditProject_DueDateBeforeStartDate_ShowsSpecificErrorAndDoesNotSave()
    {
        var tmc = await GetProjectAsync("TMC");
        var originalStart = tmc.StartDate?.Date;
        var originalDue = tmc.DueDate?.Date;
        var cut = RenderProjectDetail(tmc.Id);

        cut.Find("[data-testid=edit-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#proj-start")));

        cut.Find("#proj-start").Change("2026-06-15");
        cut.Find("#proj-due").Change("2026-06-01");
        cut.Find("[data-testid=save-project-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=project-form-errors]").TextContent;
            Assert.Contains("DueDate", err, StringComparison.OrdinalIgnoreCase);
        });

        var persisted = await ProjectService.GetProjectByIdAsync(tmc.Id);
        Assert.NotNull(persisted);
        Assert.Equal(originalStart, persisted.StartDate?.Date);
        Assert.Equal(originalDue, persisted.DueDate?.Date);
    }

    [Fact]
    public async Task ProjectDetail_ArchiveAndRestore_RequiresConfirmAndPersistsStatus()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id);

        cut.Find("[data-testid=archive-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Archive TMC")));

        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll("[data-testid=restore-project-btn]"));
            Assert.Contains("Archived", cut.Markup);
        });

        var archived = await ProjectService.GetProjectByIdAsync(tmc.Id);
        Assert.Equal(ProjectStatus.Archived, archived!.Status);

        cut.Find("[data-testid=restore-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Restore TMC")));

        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll("[data-testid=archive-project-btn]"));
            Assert.Contains("Active", cut.Markup);
        });

        var restored = await ProjectService.GetProjectByIdAsync(tmc.Id);
        Assert.Equal(ProjectStatus.Active, restored!.Status);
    }

    [Fact]
    public async Task ProjectDetail_ArchiveCancel_LeavesProjectActive()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id);

        cut.Find("[data-testid=archive-project-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Archive TMC")));

        cut.Find("[data-testid=cancel-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.NotEmpty(cut.FindAll("[data-testid=archive-project-btn]"));
        });

        var persisted = await ProjectService.GetProjectByIdAsync(tmc.Id);
        Assert.Equal(ProjectStatus.Active, persisted!.Status);
    }

    [Fact]
    public async Task ProjectDetail_MilestoneCreateAndEdit_UpdatesDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id, tab: "overview");

        cut.Find("[data-testid=new-milestone-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Milestone")));

        cut.Find("#ms-name").Input("M3 E2E Release");
        cut.Find("#ms-due").Change("2027-01-15");
        cut.Find("#ms-desc").Change("Release readiness milestone");
        cut.Find("[data-testid=save-milestone-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("M3 E2E Release", cut.Markup);
        });

        var created = await GetMilestoneByNameAsync(tmc.Id, "M3 E2E Release");
        Assert.Equal("Release readiness milestone", created.Description);
        Assert.Equal(new DateTime(2027, 1, 15), created.DueDate?.Date);

        cut.Find($"[data-testid='edit-milestone-{created.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit Milestone")));

        cut.Find("#ms-name").Input("M3 E2E Release Final");
        cut.Find("#ms-due").Change("2027-02-01");
        cut.Find("#ms-completed").Change(true);
        cut.Find("[data-testid=save-milestone-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            var row = cut.Find($"[data-testid='milestone-row-{created.Id}']");
            Assert.Contains("M3 E2E Release Final", row.TextContent);
            Assert.Contains("Completed", row.TextContent);
        });

        var updated = await GetMilestoneByNameAsync(tmc.Id, "M3 E2E Release Final");
        Assert.Equal(new DateTime(2027, 2, 1), updated.DueDate?.Date);
        Assert.True(updated.IsCompleted);
    }

    [Fact]
    public async Task ProjectDetail_MilestoneCompleteAndReopen_TogglesStatusInDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var m2 = await GetMilestoneByNameAsync(tmc.Id, "M2 Core Workspace Beta");
        Assert.False(m2.IsCompleted);

        var cut = RenderProjectDetail(tmc.Id, tab: "overview");

        cut.Find($"[data-testid='toggle-milestone-{m2.Id}']").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var row = cut.Find($"[data-testid='milestone-row-{m2.Id}']");
            Assert.Contains("Completed", row.TextContent);
            Assert.Equal("Reopen", cut.Find($"[data-testid='toggle-milestone-{m2.Id}']").TextContent.Trim());
        });

        Assert.True((await GetMilestoneByNameAsync(tmc.Id, "M2 Core Workspace Beta")).IsCompleted);

        cut.Find($"[data-testid='toggle-milestone-{m2.Id}']").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var row = cut.Find($"[data-testid='milestone-row-{m2.Id}']");
            Assert.Contains("Open", row.TextContent);
            Assert.Equal("Complete", cut.Find($"[data-testid='toggle-milestone-{m2.Id}']").TextContent.Trim());
        });

        Assert.False((await GetMilestoneByNameAsync(tmc.Id, "M2 Core Workspace Beta")).IsCompleted);
    }

    [Fact]
    public async Task ProjectDetail_MilestoneDelete_UsesConfirmDialogAndDeletesFromSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var temp = await ProjectService.CreateMilestoneAsync(tmc.Id, new SaveMilestoneRequest("Disposable Milestone"));
        var cut = RenderProjectDetail(tmc.Id, tab: "overview");

        cut.Find($"[data-testid='delete-milestone-{temp.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Milestone")));

        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll($"[data-testid='milestone-row-{temp.Id}']"));
        });

        var remaining = await ProjectService.GetMilestonesAsync(tmc.Id);
        Assert.DoesNotContain(remaining, m => m.Id == temp.Id);
    }

    [Fact]
    public async Task ProjectDetail_MilestoneDeleteCancel_PreservesMilestoneInDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var m2 = await GetMilestoneByNameAsync(tmc.Id, "M2 Core Workspace Beta");
        var cut = RenderProjectDetail(tmc.Id, tab: "overview");

        cut.Find($"[data-testid='delete-milestone-{m2.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Milestone")));

        cut.Find("[data-testid=cancel-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.NotEmpty(cut.FindAll($"[data-testid='milestone-row-{m2.Id}']"));
        });

        var remaining = await ProjectService.GetMilestonesAsync(tmc.Id);
        Assert.Contains(remaining, m => m.Id == m2.Id);
    }

    [Fact]
    public async Task ProjectDetail_MilestoneValidation_BlankAndTooLongNamesShowErrorBanner()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = RenderProjectDetail(tmc.Id, tab: "overview");

        cut.Find("[data-testid=new-milestone-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Milestone")));

        cut.Find("#ms-name").Input("   ");
        cut.Find("[data-testid=save-milestone-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Milestone name is required.", cut.Find("[data-testid=milestone-form-error]").TextContent);
        });

        cut.Find("#ms-name").Input(new string('M', 121));
        cut.Find("[data-testid=save-milestone-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("cannot exceed 120 characters", cut.Find("[data-testid=milestone-form-error]").TextContent);
        });
    }
}
