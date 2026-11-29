using AngleSharp.Html.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TasksManager.Application;
using TasksManager.Application.Common;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Services;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;
using TasksManager.Infrastructure;
using TasksManager.Infrastructure.Persistence;
using TasksManager.Web.Components.ProjectTabs;
using TasksManager.Web.Services;

namespace TasksManager.Web.Tests;

public class ReposQualityHistoryTests : M4TestBase
{
    // --- F11: ReposTab ---

    [Fact]
    public async Task ReposTab_RendersSeededRepositoriesAndNotes()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<ReposTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("https://github.com/acme/tasks-manager", cut.Markup);
            Assert.Contains("https://gitlab.com/acme/tasks-infra-deploy", cut.Markup);
            Assert.Contains("Architecture Decisions", cut.Markup);
            Assert.Contains("Release Checklist", cut.Markup);
        });
    }

    [Fact]
    public async Task ReposTab_AddEditAndDeleteRepository_UpdatesDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<ReposTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-repo-btn]")));

        cut.Find("[data-testid=add-repo-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add repository")));

        cut.Find("#rp-url").Change("https://github.com/acme/tasks-e2e");
        cut.Find("#rp-prov").Change(RepositoryProvider.Bitbucket.ToString());
        cut.Find("#rp-br").Change("develop");
        cut.Find("#rp-nt").Change("E2E mirror");
        FindDialog(cut, "Add repository").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("https://github.com/acme/tasks-e2e", cut.Markup);
        });

        var repo = (await ProjectService.GetRepositoryLinksAsync(tmc.Id))
            .Single(r => r.Url == "https://github.com/acme/tasks-e2e");
        Assert.Equal(RepositoryProvider.Bitbucket, repo.Provider);
        Assert.Equal("develop", repo.DefaultBranch);

        cut.Find($"[data-testid='edit-repo-{repo.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit repository")));
        cut.Find("#rp-br").Change("release");
        FindDialog(cut, "Edit repository").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("release", cut.Markup);
        });
        Assert.Equal("release", (await ProjectService.GetRepositoryLinksAsync(tmc.Id)).Single(r => r.Id == repo.Id).DefaultBranch);

        cut.Find($"[data-testid='delete-repo-{repo.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Repository Link")));
        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
            Assert.DoesNotContain("https://github.com/acme/tasks-e2e", cut.Markup));
        Assert.DoesNotContain(await ProjectService.GetRepositoryLinksAsync(tmc.Id), r => r.Id == repo.Id);
    }

    [Fact]
    public async Task ReposTab_AddEditAndDeleteNote_UpdatesDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<ReposTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-note-btn]")));

        cut.Find("[data-testid=add-note-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add note")));

        cut.Find("#nt-t").Change("Deployment Runbook");
        cut.Find("#nt-b").Change("Run migrations before starting app.");
        FindDialog(cut, "Add note").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("Deployment Runbook", cut.Markup);
        });

        var note = (await ProjectService.GetNotesAsync(tmc.Id)).Single(n => n.Title == "Deployment Runbook");

        cut.Find($"[data-testid='edit-note-{note.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit note")));
        cut.Find("#nt-t").Change("Deployment Runbook v2");
        FindDialog(cut, "Edit note").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("Deployment Runbook v2", cut.Markup);
        });

        cut.Find($"[data-testid='delete-note-{note.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Project Note")));
        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.DoesNotContain("Deployment Runbook v2", cut.Markup));
        Assert.DoesNotContain(await ProjectService.GetNotesAsync(tmc.Id), n => n.Id == note.Id);
    }

    [Theory]
    [InlineData("not-a-valid-url")]
    [InlineData("ftp://example.com/repo.git")]
    [InlineData("   ")]
    public async Task ReposTab_InvalidRepositoryUrl_ShowsRepoFormErrorsAndDoesNotSave(string invalidUrl)
    {
        var tmc = await GetProjectAsync("TMC");
        var beforeCount = (await ProjectService.GetRepositoryLinksAsync(tmc.Id)).Count;

        var cut = Render<ReposTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-repo-btn]")));

        cut.Find("[data-testid=add-repo-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add repository")));

        cut.Find("#rp-url").Change(invalidUrl);
        FindDialog(cut, "Add repository").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=repo-form-errors]").TextContent;
            Assert.False(string.IsNullOrWhiteSpace(err));
        });

        Assert.Equal(beforeCount, (await ProjectService.GetRepositoryLinksAsync(tmc.Id)).Count);
    }

    [Fact]
    public async Task ReposTab_BlankDefaultBranch_AndSplitRepoVsNoteErrors_RemainIsolated()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<ReposTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-repo-btn]")));

        // Trigger repo error (blank branch)
        cut.Find("[data-testid=add-repo-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add repository")));
        cut.Find("#rp-url").Change("https://github.com/acme/valid");
        cut.Find("#rp-br").Change("   ");
        FindDialog(cut, "Add repository").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=repo-form-errors]")));
        FindDialog(cut, "Add repository").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // Open Note modal -> repo error does not appear; trigger note error independently
        cut.Find("[data-testid=add-note-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add note")));
        Assert.Empty(cut.FindAll("[data-testid=note-form-errors]"));

        cut.Find("#nt-t").Change("   ");
        cut.Find("#nt-b").Change("Body");
        FindDialog(cut, "Add note").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=note-form-errors]")));
        FindDialog(cut, "Add note").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // Reopen Repo modal -> previous repo errors cleared
        cut.Find("[data-testid=add-repo-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=repo-form-errors]")));
    }

    [Fact]
    public async Task ReposTab_SshUrl_ConfirmCancel_RefreshToken_AndEmptyStates_WorkCleanly()
    {
        var tmc = await GetProjectAsync("TMC");
        var repo = (await ProjectService.GetRepositoryLinksAsync(tmc.Id)).First();
        var note = (await ProjectService.GetNotesAsync(tmc.Id)).First();

        var cut = Render<ReposTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 0));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-repo-btn]")));

        // 1. ssh:// URL accepted and persisted
        cut.Find("[data-testid=add-repo-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add repository")));
        cut.Find("#rp-url").Change("ssh://git@github.com/acme/repo-ssh.git");
        FindDialog(cut, "Add repository").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Contains("ssh://git@github.com/acme/repo-ssh.git", cut.Markup));
        Assert.Contains(await ProjectService.GetRepositoryLinksAsync(tmc.Id), r => r.Url == "ssh://git@github.com/acme/repo-ssh.git");

        // 2. ConfirmDialog Cancel preserves repo & note
        cut.Find($"[data-testid='delete-repo-{repo.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Repository Link")));
        cut.Find("[data-testid=cancel-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.Contains(await ProjectService.GetRepositoryLinksAsync(tmc.Id), r => r.Id == repo.Id);

        cut.Find($"[data-testid='delete-note-{note.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Project Note")));
        cut.Find("[data-testid=cancel-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.Contains(await ProjectService.GetNotesAsync(tmc.Id), n => n.Id == note.Id);

        // 3. RefreshToken reload picks up external repo & note
        await ProjectService.CreateRepositoryLinkAsync(tmc.Id, new SaveRepositoryLinkRequest("https://github.com/acme/refreshed-repo"));
        await ProjectService.CreateNoteAsync(tmc.Id, new SaveProjectNoteRequest("Refreshed Note", "Synced body"));
        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 1));
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("https://github.com/acme/refreshed-repo", cut.Markup);
            Assert.Contains("Refreshed Note", cut.Markup);
        });

        // 4. Empty repos & notes states on fresh project
        var wf = await GetWorkflowByNameAsync("Software Delivery");
        var emptyProj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Empty Repos", "ERP", wf.Id));
        var emptyCut = Render<ReposTab>(p => p.Add(x => x.ProjectId, emptyProj.Id));
        await WaitForAssertionAsync(emptyCut, () =>
        {
            Assert.Contains("No repositories linked.", emptyCut.Markup);
            Assert.Contains("No notes yet.", emptyCut.Markup);
        });
    }

    // --- F12: TestsTab ---

    [Fact]
    public async Task TestsTab_RendersSeededTestCasesAndStatusSummaryTones()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<TestsTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Task stage move enforces transitions", cut.Markup);
            Assert.Contains("Workflow JSON rejects dangling transition", cut.Markup);
            var summary = cut.Find("[data-testid=tests-status-summary]");
            Assert.Contains("Passing: 1", summary.TextContent);
            Assert.Contains("Failing: 1", summary.TextContent);
            Assert.NotEmpty(summary.QuerySelectorAll(".badge-tone-lime"));
            Assert.NotEmpty(summary.QuerySelectorAll(".badge-tone-red"));
        });
    }

    [Fact]
    public async Task TestsTab_FilterByStatus_FiltersRows()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<TestsTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.Equal(4, cut.FindAll("tbody tr").Count));

        cut.Find("[data-testid=tests-status-filter]").Change(TestCaseStatus.Failing.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("tbody tr");
            Assert.Single(rows);
            Assert.Contains("Workflow JSON rejects dangling transition", rows[0].TextContent);
        });

        cut.Find("[data-testid=tests-status-filter]").Change(string.Empty);
        await WaitForAssertionAsync(cut, () => Assert.Equal(4, cut.FindAll("tbody tr").Count));
    }

    [Fact]
    public async Task TestsTab_CreateAndEditWithTaskIdLink_UpdatesDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var t7 = await GetTaskByTitleAsync(tmc.Id, "Docker Compose Production Hardening");
        var changed = 0;

        var cut = Render<TestsTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-test-btn]")));

        cut.Find("[data-testid=new-test-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New test case")));

        cut.Find("#tc-name").Change("Healthcheck returns 200");
        cut.Find("#tc-target").Change("GET /health");
        cut.Find("#tc-status").Change(TestCaseStatus.Written.ToString());
        cut.Find("#tc-task").Change(t7.Id.ToString());
        cut.Find("#tc-notes").Change("Covers compose readiness");

        FindDialog(cut, "New test case").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("Healthcheck returns 200", cut.Markup);
            Assert.Contains("Docker Compose Production Hardening", cut.Markup);
            Assert.True(changed >= 1);
        });

        var created = (await QualityService.GetTestCasesAsync(tmc.Id)).Single(t => t.Name == "Healthcheck returns 200");
        Assert.Equal(t7.Id, created.TaskId);

        cut.Find($"[data-testid='edit-test-{created.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit test case")));
        cut.Find("#tc-status").Change(TestCaseStatus.Passing.ToString());
        FindDialog(cut, "Edit test case").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        var updated = (await QualityService.GetTestCasesAsync(tmc.Id)).Single(t => t.Id == created.Id);
        Assert.Equal(TestCaseStatus.Passing, updated.Status);
    }

    [Fact]
    public async Task TestsTab_InlineStatusChange_AndDelete_PersistToSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var failing = (await QualityService.GetTestCasesAsync(tmc.Id)).First(t => t.Status == TestCaseStatus.Failing);
        var changed = 0;

        var cut = Render<TestsTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='test-status-{failing.Id}']")));

        cut.Find($"[data-testid='test-status-{failing.Id}']").Change(TestCaseStatus.Passing.ToString());

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.True(changed >= 1);
            Assert.Equal(TestCaseStatus.Passing.ToString(), cut.Find($"[data-testid='test-status-{failing.Id}']").GetAttribute("value"));
        });

        Assert.Equal(TestCaseStatus.Passing, (await QualityService.GetTestCasesAsync(tmc.Id)).Single(t => t.Id == failing.Id).Status);

        cut.Find($"[data-testid='delete-test-{failing.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Test Case")));
        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll($"[data-testid='test-status-{failing.Id}']")));
        Assert.DoesNotContain(await QualityService.GetTestCasesAsync(tmc.Id), t => t.Id == failing.Id);
    }

    [Fact]
    public async Task TestsTab_Validation_AndFailedInlineStatusRevert_WorkCleanly()
    {
        var tmc = await GetProjectAsync("TMC");
        var passing = (await QualityService.GetTestCasesAsync(tmc.Id)).First(t => t.Status == TestCaseStatus.Passing);

        var cut = Render<TestsTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-test-btn]")));

        // Blank name / target validation
        cut.Find("[data-testid=new-test-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New test case")));
        FindDialog(cut, "New test case").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=test-form-errors]").TextContent;
            Assert.Contains("Test case name is required.", err);
            Assert.Contains("Target is required.", err);
        });
        FindDialog(cut, "New test case").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // Failed inline status change ("999" passes Enum.TryParse but fails Enum.IsDefined -> DomainValidationException)
        cut.Find($"[data-testid='test-status-{passing.Id}']").Change("999");

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(TestCaseStatus.Passing.ToString(), cut.Find($"[data-testid='test-status-{passing.Id}']").GetAttribute("value"));
            Assert.Contains(ToastService.Messages, m => m.Title == "Update failed");
        });
    }

    [Fact]
    public async Task TestsTab_ClearTaskId_ConfirmCancel_RefreshToken_EmptyState_AndConcurrentDeleteRevert()
    {
        var tmc = await GetProjectAsync("TMC");
        var linked = (await QualityService.GetTestCasesAsync(tmc.Id)).First(t => t.TaskId.HasValue);

        var cut = Render<TestsTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 0));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='edit-test-{linked.Id}']")));

        // 1. Clear TaskId back to None on Edit
        cut.Find($"[data-testid='edit-test-{linked.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit test case")));
        cut.Find("#tc-task").Change(string.Empty);
        FindDialog(cut, "Edit test case").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.Null((await QualityService.GetTestCasesAsync(tmc.Id)).Single(t => t.Id == linked.Id).TaskId);

        // 2. ConfirmDialog Cancel preserves test case
        cut.Find($"[data-testid='delete-test-{linked.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Test Case")));
        cut.Find("[data-testid=cancel-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.Contains(await QualityService.GetTestCasesAsync(tmc.Id), t => t.Id == linked.Id);

        // 3. RefreshToken reload picks up external test case
        var refreshed = await QualityService.CreateTestCaseAsync(tmc.Id, new SaveTestCaseRequest("Refreshed Test Case", "Target.cs"));
        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 1));
        await WaitForAssertionAsync(cut, () => Assert.Contains("Refreshed Test Case", cut.Markup));

        // 4. Concurrent delete before inline status change -> NotFoundException toast + row removed
        await QualityService.DeleteTestCaseAsync(refreshed.Id);
        cut.Find($"[data-testid='test-status-{refreshed.Id}']").Change(TestCaseStatus.Passing.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains(ToastService.Messages, m => m.Title == "Update failed");
            Assert.Empty(cut.FindAll($"[data-testid='test-status-{refreshed.Id}']"));
        });

        // 5. Empty state on fresh project
        var wf = await GetWorkflowByNameAsync("Software Delivery");
        var emptyProj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Empty Tests", "ETS", wf.Id));
        var emptyCut = Render<TestsTab>(p => p.Add(x => x.ProjectId, emptyProj.Id));
        await WaitForAssertionAsync(emptyCut, () => Assert.Contains("No test cases", emptyCut.Find("[data-testid=empty-state]").TextContent));
    }

    // --- F13: IssuesTab ---

    [Fact]
    public async Task IssuesTab_RendersSeededIssuesTaskTitlesAndResolvedDate()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<IssuesTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("SQLite decimal SUM NotSupportedException", cut.Markup);
            Assert.Contains("Implement EF Core AuditInterceptor", cut.Markup);
            Assert.Contains("Resolved ", cut.Markup);
        });
    }

    [Fact]
    public async Task IssuesTab_FiltersBySearchStatusAndSeverity_FilterRows()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<IssuesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.Equal(4, cut.FindAll("tbody tr").Count));

        cut.Find("[data-testid=issues-search-input]").Input("self-loop");
        await WaitForAssertionAsync(cut, () => Assert.Single(cut.FindAll("tbody tr")));
        cut.Find("[data-testid=issues-search-input]").Input(string.Empty);
        await WaitForAssertionAsync(cut, () => Assert.Equal(4, cut.FindAll("tbody tr").Count));

        cut.Find("[data-testid=issues-status-filter]").Change(IssueStatus.Open.ToString());
        await WaitForAssertionAsync(cut, () => Assert.Equal(2, cut.FindAll("tbody tr").Count));

        cut.Find("[data-testid=issues-severity-filter]").Change(IssueSeverity.Critical.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            var rows = cut.FindAll("tbody tr");
            Assert.Single(rows);
            Assert.Contains("self-loop", rows[0].TextContent);
        });
    }

    [Fact]
    public async Task IssuesTab_CreateEditInlineStatusAndDelete_UpdatesDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var t7 = await GetTaskByTitleAsync(tmc.Id, "Docker Compose Production Hardening");
        var changed = 0;

        var cut = Render<IssuesTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-issue-btn]")));

        cut.Find("[data-testid=new-issue-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New issue")));

        cut.Find("#is-title").Change("Missing non-root user in Dockerfile");
        cut.Find("#is-sev").Change(IssueSeverity.Error.ToString());
        cut.Find("#is-status").Change(IssueStatus.Acknowledged.ToString());
        cut.Find("#is-task").Change(t7.Id.ToString());
        cut.Find("#is-src").Change("Docker lint");
        cut.Find("#is-det").Change("Container runs as root.");

        FindDialog(cut, "New issue").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("Missing non-root user in Dockerfile", cut.Markup);
            Assert.Contains("Docker Compose Production Hardening", cut.Markup);
        });

        var created = (await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id)))
            .Single(i => i.Title == "Missing non-root user in Dockerfile");
        Assert.Equal(t7.Id, created.TaskId);
        Assert.Equal(IssueStatus.Acknowledged, created.Status);
        Assert.Null(created.ResolvedAt);

        // Inline status change to Resolved -> sets ResolvedAt; back to Open -> clears ResolvedAt
        cut.Find($"[data-testid='issue-status-{created.Id}']").Change(IssueStatus.Resolved.ToString());
        await WaitForAssertionAsync(cut, () => Assert.True(changed >= 1));
        Assert.NotNull((await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id))).Single(i => i.Id == created.Id).ResolvedAt);

        cut.Find($"[data-testid='issue-status-{created.Id}']").Change(IssueStatus.Open.ToString());
        await WaitForAssertionAsync(cut, () =>
            Assert.Equal(IssueStatus.Open.ToString(), cut.Find($"[data-testid='issue-status-{created.Id}']").GetAttribute("value")));
        Assert.Null((await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id))).Single(i => i.Id == created.Id).ResolvedAt);

        // Edit modal
        cut.Find($"[data-testid='edit-issue-{created.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit issue")));
        cut.Find("#is-status").Change(IssueStatus.Resolved.ToString());
        FindDialog(cut, "Edit issue").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));

        // Delete with ConfirmDialog
        cut.Find($"[data-testid='delete-issue-{created.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Issue")));
        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll($"[data-testid='delete-issue-{created.Id}']")));
        Assert.DoesNotContain(await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id)), i => i.Id == created.Id);
    }

    [Fact]
    public async Task IssuesTab_Validation_AndFailedInlineStatusRevert_WorkCleanly()
    {
        var tmc = await GetProjectAsync("TMC");
        var openIssue = (await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id, Status: IssueStatus.Open))).First();

        var cut = Render<IssuesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-issue-btn]")));

        cut.Find("[data-testid=new-issue-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New issue")));
        FindDialog(cut, "New issue").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Issue title is required.", cut.Find("[data-testid=issue-form-errors]").TextContent));
        FindDialog(cut, "New issue").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        cut.Find($"[data-testid='issue-status-{openIssue.Id}']").Change("999");

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(IssueStatus.Open.ToString(), cut.Find($"[data-testid='issue-status-{openIssue.Id}']").GetAttribute("value"));
            Assert.Contains(ToastService.Messages, m => m.Title == "Update failed");
        });
    }

    [Fact]
    public async Task IssuesTab_ClearTaskId_ConfirmCancel_RefreshToken_EmptyState_AndConcurrentDeleteRevert()
    {
        var tmc = await GetProjectAsync("TMC");
        var linked = (await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id))).First(i => i.TaskId.HasValue);

        var cut = Render<IssuesTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 0));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='edit-issue-{linked.Id}']")));

        // 1. Clear TaskId back to None on Edit
        cut.Find($"[data-testid='edit-issue-{linked.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit issue")));
        cut.Find("#is-task").Change(string.Empty);
        FindDialog(cut, "Edit issue").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.Null((await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id))).Single(i => i.Id == linked.Id).TaskId);

        // 2. ConfirmDialog Cancel preserves issue
        cut.Find($"[data-testid='delete-issue-{linked.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Issue")));
        cut.Find("[data-testid=cancel-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.Contains(await QualityService.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id)), i => i.Id == linked.Id);

        // 3. RefreshToken reload picks up external issue
        var refreshed = await QualityService.CreateIssueAsync(tmc.Id, new SaveIssueEntryRequest(IssueSeverity.Warning, "Refreshed Issue Entry"));
        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 1));
        await WaitForAssertionAsync(cut, () => Assert.Contains("Refreshed Issue Entry", cut.Markup));

        // 4. Concurrent delete before inline status change -> NotFoundException toast + row removed
        await QualityService.DeleteIssueAsync(refreshed.Id);
        cut.Find($"[data-testid='issue-status-{refreshed.Id}']").Change(IssueStatus.Resolved.ToString());
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains(ToastService.Messages, m => m.Title == "Update failed");
            Assert.Empty(cut.FindAll($"[data-testid='issue-status-{refreshed.Id}']"));
        });

        // 5. Empty state on fresh project
        var wf = await GetWorkflowByNameAsync("Software Delivery");
        var emptyProj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Empty Issues", "EIS", wf.Id));
        var emptyCut = Render<IssuesTab>(p => p.Add(x => x.ProjectId, emptyProj.Id));
        await WaitForAssertionAsync(emptyCut, () => Assert.Contains("No issues", emptyCut.Find("[data-testid=empty-state]").TextContent));
    }

    // --- F14: HistoryTab ---

    [Fact]
    public async Task HistoryTab_RendersChangeLogEntriesFieldDiffsAndFilters()
    {
        var tmc = await GetProjectAsync("TMC");
        var t5 = await GetTaskByTitleAsync(tmc.Id, "Write Workflow JSON Round-Trip Tests");
        var detail = (await TaskService.GetTaskDetailAsync(t5.Id))!;

        await TaskService.UpdateTaskAsync(t5.Id, new UpdateTaskRequest(
            "Write Workflow JSON Round-Trip Tests Audited",
            detail.Description,
            detail.StageId,
            TaskPriority.Critical,
            detail.AssigneeId,
            detail.EstimateHours,
            detail.StartDate,
            detail.DueDate,
            detail.ParentTaskId,
            detail.MilestoneId,
            detail.Tags));

        await ProjectService.CreateMilestoneAsync(tmc.Id, new SaveMilestoneRequest("History Audit Milestone"));

        var cut = Render<HistoryTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            var items = cut.FindAll(".activity-item");
            Assert.True(items.Count >= 2);
            Assert.Contains("TaskItem", cut.Markup);
            Assert.Contains("Milestone", cut.Markup);
            Assert.Contains("Write Workflow JSON Round-Trip Tests Audited", cut.Markup);
            Assert.Contains("title:", cut.Markup);
            Assert.Contains("Write Workflow JSON Round-Trip Tests", cut.Markup);
            Assert.Contains("priority:", cut.Markup);
            Assert.Contains("Medium", cut.Markup);
            Assert.Contains("Critical", cut.Markup);
            Assert.Contains("name:", cut.Markup);
            Assert.Contains("History Audit Milestone", cut.Markup);
        });

        cut.Find("[data-testid=history-entity-filter]").Change("Milestone");
        await WaitForAssertionAsync(cut, () =>
        {
            var items = cut.FindAll(".activity-item");
            Assert.All(items, item => Assert.Contains("Milestone", item.TextContent));
        });

        cut.Find("[data-testid=history-action-filter]").Change(AuditAction.Deleted.ToString());
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("No matching history", cut.Find("[data-testid=empty-state]").TextContent));

        cut.Find("[data-testid=history-entity-filter]").Change(string.Empty);
        cut.Find("[data-testid=history-action-filter]").Change(string.Empty);
        await WaitForAssertionAsync(cut, () => Assert.True(cut.FindAll(".activity-item").Count >= 2));
    }

    [Fact]
    public async Task HistoryTab_RefreshButtonAndRefreshToken_ReloadNewHistoryEntries()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<HistoryTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 0));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=history-refresh-btn]")));

        await ProjectService.CreateNoteAsync(tmc.Id, new SaveProjectNoteRequest("Audit Note 1", "Body 1"));
        cut.Find("[data-testid=history-refresh-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.Contains("ProjectNote", cut.Markup));

        await ProjectService.CreateMilestoneAsync(tmc.Id, new SaveMilestoneRequest("RefreshToken Audit Milestone"));
        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 1));

        await WaitForAssertionAsync(cut, () => Assert.Contains("Milestone", cut.Markup));
    }

    [Fact]
    public async Task HistoryTab_500EntryClamp_LoadMorePaginatesThenShowsCappedHint()
    {
        var tmc = await GetProjectAsync("TMC");

        await using (var db = await DbFactory.CreateDbContextAsync())
        {
            var baseTime = DateTime.UtcNow.AddMinutes(-600);
            for (var i = 0; i < 520; i++)
            {
                db.ChangeLogs.Add(new ChangeLog(
                    "TaskItem",
                    Guid.NewGuid().ToString(),
                    AuditAction.Updated,
                    "{\"title\":{\"old\":\"OldTitleA\",\"new\":\"NewTitleB\"}}",
                    projectId: tmc.Id,
                    actorName: "Seeder",
                    utcNow: baseTime.AddSeconds(i)));
            }
            await db.SaveChangesAsync();
        }

        var cut = Render<HistoryTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(50, cut.FindAll(".activity-item").Count);
            Assert.NotEmpty(cut.FindAll("[data-testid=history-load-more-btn]"));
            Assert.Empty(cut.FindAll("[data-testid=history-capped-hint]"));
            Assert.Contains("title:", cut.Markup);
            Assert.Contains("OldTitleA", cut.Markup);
            Assert.Contains("NewTitleB", cut.Markup);
            Assert.DoesNotContain("∅ → ∅", cut.Markup);
        });

        // Click Load more 9 times: 50 -> 100 -> ... -> 500
        for (var step = 1; step <= 9; step++)
        {
            var expectedCount = (step + 1) * 50;
            cut.Find("[data-testid=history-load-more-btn]").Click();
            await WaitForAssertionAsync(cut, () => Assert.Equal(expectedCount, cut.FindAll(".activity-item").Count));
        }

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=history-load-more-btn]"));
            Assert.Contains("Showing the most recent 500 entries.", cut.Find("[data-testid=history-capped-hint]").TextContent);
        });
    }

    [Fact]
    public async Task HistoryTab_EmptyState_AndProjectIdSwitchResetsTakeAndFilters()
    {
        var tmc = await GetProjectAsync("TMC");
        var wf = await GetWorkflowByNameAsync("Software Delivery");
        var emptyProj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Empty History", "EHS", wf.Id));

        // 1. Empty state on fresh project with 0 ChangeLogs
        await using (var db = await DbFactory.CreateDbContextAsync())
        {
            var initialLogs = await db.ChangeLogs.Where(c => c.ProjectId == emptyProj.Id).ToListAsync();
            db.ChangeLogs.RemoveRange(initialLogs);
            await db.SaveChangesAsync();
        }
        var emptyCut = Render<HistoryTab>(p => p.Add(x => x.ProjectId, emptyProj.Id));
        await WaitForAssertionAsync(emptyCut, () =>
            Assert.Contains("No history yet", emptyCut.Find("[data-testid=empty-state]").TextContent));

        // 2. Seed > 50 entries on TMC, paginate to 100 and set filters, then switch ProjectId -> resets take & filters
        await using (var db = await DbFactory.CreateDbContextAsync())
        {
            var baseTime = DateTime.UtcNow.AddMinutes(-120);
            for (var i = 0; i < 65; i++)
            {
                db.ChangeLogs.Add(new ChangeLog(
                    "TaskItem",
                    Guid.NewGuid().ToString(),
                    AuditAction.Updated,
                    "{\"title\":{\"old\":\"Before\",\"new\":\"After\"}}",
                    projectId: tmc.Id,
                    actorName: "Seeder",
                    utcNow: baseTime.AddSeconds(i)));
            }
            await db.SaveChangesAsync();
        }

        await ProjectService.CreateMilestoneAsync(emptyProj.Id, new SaveMilestoneRequest("EHS Milestone"));

        var cut = Render<HistoryTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.Equal(50, cut.FindAll(".activity-item").Count));

        cut.Find("[data-testid=history-load-more-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Equal(100, cut.FindAll(".activity-item").Count));

        cut.Find("[data-testid=history-entity-filter]").Change("TaskItem");
        cut.Find("[data-testid=history-action-filter]").Change(AuditAction.Updated.ToString());

        // Switch to emptyProj -> filters reset to "" so Milestone Created appears
        cut.Render(p => p.Add(x => x.ProjectId, emptyProj.Id));
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Equal(string.Empty, ((IHtmlSelectElement)cut.Find("[data-testid=history-entity-filter]")).Value);
            Assert.Equal(string.Empty, ((IHtmlSelectElement)cut.Find("[data-testid=history-action-filter]")).Value);
            Assert.Contains("Milestone", cut.Markup);
        });

        // Switch back to TMC -> _take was reset to 50
        cut.Render(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.Equal(50, cut.FindAll(".activity-item").Count));
    }
}

public sealed class QualityInlineRevertTests : BunitContext
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"tasksmanager-bunit-qrev-{Guid.NewGuid():N}.db");
    private bool _failStatusUpdates;

    public QualityInlineRevertTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddApplication();
        Services.AddInfrastructure($"Data Source={_dbPath}");
        Services.AddScoped<IToastService, ToastService>();
        Services.AddScoped<QualityService>();
        Services.AddScoped<IQualityService>(sp => new FailingStatusQualityDecorator(
            sp.GetRequiredService<QualityService>(),
            () => _failStatusUpdates));

        var factory = Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        using var db = factory.CreateDbContext();
        db.Database.Migrate();
        DbSeeder.SeedAsync(db).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task TestsTab_ValidEnumServiceFailure_RevertsBothSelectValueAndAttribute()
    {
        var projects = await Services.GetRequiredService<IProjectService>().GetProjectsAsync();
        var tmc = projects.First(p => p.Key == "TMC");
        var quality = Services.GetRequiredService<IQualityService>();
        var passing = (await quality.GetTestCasesAsync(tmc.Id)).First(t => t.Status == TestCaseStatus.Passing);

        var cut = Render<TestsTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll($"[data-testid='test-status-{passing.Id}']")), TimeSpan.FromSeconds(10));

        _failStatusUpdates = true;
        cut.Find($"[data-testid='test-status-{passing.Id}']").Change(TestCaseStatus.Failing.ToString());

        cut.WaitForAssertion(() =>
        {
            var select = cut.Find($"[data-testid='test-status-{passing.Id}']");
            Assert.Equal(TestCaseStatus.Passing.ToString(), ((IHtmlSelectElement)select).Value);
            Assert.Equal(TestCaseStatus.Passing.ToString(), select.GetAttribute("value"));
            Assert.Contains(Services.GetRequiredService<IToastService>().Messages, m => m.Title == "Update failed");
        }, TimeSpan.FromSeconds(10));

        Assert.Equal(TestCaseStatus.Passing, (await quality.GetTestCasesAsync(tmc.Id)).Single(t => t.Id == passing.Id).Status);
    }

    [Fact]
    public async Task IssuesTab_ValidEnumServiceFailure_RevertsBothSelectValueAndAttribute()
    {
        var projects = await Services.GetRequiredService<IProjectService>().GetProjectsAsync();
        var tmc = projects.First(p => p.Key == "TMC");
        var quality = Services.GetRequiredService<IQualityService>();
        var openIssue = (await quality.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id, Status: IssueStatus.Open))).First();

        var cut = Render<IssuesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll($"[data-testid='issue-status-{openIssue.Id}']")), TimeSpan.FromSeconds(10));

        _failStatusUpdates = true;
        cut.Find($"[data-testid='issue-status-{openIssue.Id}']").Change(IssueStatus.Resolved.ToString());

        cut.WaitForAssertion(() =>
        {
            var select = cut.Find($"[data-testid='issue-status-{openIssue.Id}']");
            Assert.Equal(IssueStatus.Open.ToString(), ((IHtmlSelectElement)select).Value);
            Assert.Equal(IssueStatus.Open.ToString(), select.GetAttribute("value"));
            Assert.Contains(Services.GetRequiredService<IToastService>().Messages, m => m.Title == "Update failed");
        }, TimeSpan.FromSeconds(10));

        Assert.Equal(IssueStatus.Open, (await quality.GetIssuesAsync(new IssueFilterRequest(ProjectId: tmc.Id))).Single(i => i.Id == openIssue.Id).Status);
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

    private sealed class FailingStatusQualityDecorator(IQualityService inner, Func<bool> shouldFail) : IQualityService
    {
        public Task<IReadOnlyList<TestCaseDto>> GetTestCasesAsync(Guid projectId, TestCaseStatus? status = null, CancellationToken ct = default)
            => inner.GetTestCasesAsync(projectId, status, ct);

        public Task<TestCaseDto> CreateTestCaseAsync(Guid projectId, SaveTestCaseRequest request, CancellationToken ct = default)
            => inner.CreateTestCaseAsync(projectId, request, ct);

        public Task<TestCaseDto> UpdateTestCaseAsync(Guid testCaseId, SaveTestCaseRequest request, CancellationToken ct = default)
            => inner.UpdateTestCaseAsync(testCaseId, request, ct);

        public Task<TestCaseDto> UpdateTestCaseStatusAsync(Guid testCaseId, TestCaseStatus status, CancellationToken ct = default)
            => shouldFail()
                ? throw new DomainValidationException("Simulated server failure updating test case status.")
                : inner.UpdateTestCaseStatusAsync(testCaseId, status, ct);

        public Task DeleteTestCaseAsync(Guid testCaseId, CancellationToken ct = default)
            => inner.DeleteTestCaseAsync(testCaseId, ct);

        public Task<IReadOnlyList<IssueEntryDto>> GetIssuesAsync(IssueFilterRequest? filter = null, CancellationToken ct = default)
            => inner.GetIssuesAsync(filter, ct);

        public Task<IssueEntryDto> CreateIssueAsync(Guid projectId, SaveIssueEntryRequest request, CancellationToken ct = default)
            => inner.CreateIssueAsync(projectId, request, ct);

        public Task<IssueEntryDto> UpdateIssueAsync(Guid issueId, SaveIssueEntryRequest request, CancellationToken ct = default)
            => inner.UpdateIssueAsync(issueId, request, ct);

        public Task<IssueEntryDto> ChangeIssueStatusAsync(Guid issueId, IssueStatus newStatus, CancellationToken ct = default)
            => shouldFail()
                ? throw new DomainValidationException("Simulated server failure changing issue status.")
                : inner.ChangeIssueStatusAsync(issueId, newStatus, ct);

        public Task DeleteIssueAsync(Guid issueId, CancellationToken ct = default)
            => inner.DeleteIssueAsync(issueId, ct);
    }
}
