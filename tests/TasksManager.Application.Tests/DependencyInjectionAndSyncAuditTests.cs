using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Tests.Fixtures;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;
using TasksManager.Infrastructure;
using TasksManager.Infrastructure.Persistence;

namespace TasksManager.Application.Tests;

public sealed class DependencyInjectionAndSyncAuditTests
{
    [Fact]
    public void AddApplicationAndAddInfrastructure_ResolveAllServicesWithScopeValidation()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        services.AddInfrastructure("Data Source=:memory:");

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        Assert.NotNull(sp.GetRequiredService<IDashboardService>());
        Assert.NotNull(sp.GetRequiredService<IProjectService>());
        Assert.NotNull(sp.GetRequiredService<ITaskService>());
        Assert.NotNull(sp.GetRequiredService<IWorkflowService>());
        Assert.NotNull(sp.GetRequiredService<IPeopleService>());
        Assert.NotNull(sp.GetRequiredService<IResourceService>());
        Assert.NotNull(sp.GetRequiredService<IQualityService>());
        Assert.NotNull(sp.GetRequiredService<IChangeLogService>());
        Assert.NotNull(sp.GetRequiredService<ISettingsService>());
        Assert.NotNull(sp.GetRequiredService<ICurrentUserService>());
        Assert.NotNull(sp.GetRequiredService<IDbContextFactory<AppDbContext>>());

        var user = sp.GetRequiredService<ICurrentUserService>();
        Assert.Equal("Local Admin", user.DisplayName);
        Assert.True(user.IsAuthenticated);
    }

    [Fact]
    public async Task SyncSaveChanges_TriggersAuditInterceptorAndLogsIndirectProjectId()
    {
        await using var ws = new TestWorkspace();
        await ws.InitializeAsync();

        var wf = await ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Sync Flow", null, true,
            [new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null)],
            []));
        var project = await ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("SyncProj", "SYN", wf.Id));
        var task = await ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest("Sync Task"));

        await using (var db = ws.CreateDbContext())
        {
            var comment = new Comment(task.Id, "Synchronous comment");
            db.Comments.Add(comment);
            var saved = db.SaveChanges();
            Assert.True(saved >= 2);
        }

        var history = await ws.ChangeLogService.GetProjectHistoryAsync(project.Id, 50);
        Assert.Contains(history, h => h.EntityType == nameof(Comment) && h.ProjectId == project.Id && h.Action == AuditAction.Created);
    }

    [Fact]
    public async Task WorkflowService_StageAndTransitionMethods_WorkIndividually()
    {
        await using var ws = new TestWorkspace();
        await ws.InitializeAsync();

        var wf = await ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Stage Ops", null, true,
            [new SaveWorkflowStageRequest(null, "Start", StageCategory.Todo, "#22d3ee", 0, null)],
            []));

        var addedStage = await ws.WorkflowService.AddStageAsync(wf.Id, new SaveWorkflowStageRequest(
            null, "Finish", StageCategory.Done, "#a3e635", 1, null));
        var updatedStage = await ws.WorkflowService.UpdateStageAsync(addedStage.Id, new SaveWorkflowStageRequest(
            addedStage.Id, "Completed", StageCategory.Done, "#a3e635", 1, null));
        Assert.Equal("Completed", updatedStage.Name);

        await ws.WorkflowService.SetTransitionAsync(wf.Id, wf.Stages[0].Id, updatedStage.Id, allowed: true, name: "Complete");
        var detail = await ws.WorkflowService.GetWorkflowByIdAsync(wf.Id);
        Assert.Single(detail!.Transitions);
        Assert.Equal("Complete", detail.Transitions[0].Name);

        await ws.WorkflowService.SetTransitionAsync(wf.Id, wf.Stages[0].Id, updatedStage.Id, allowed: false);
        var afterRemove = await ws.WorkflowService.GetWorkflowByIdAsync(wf.Id);
        Assert.Empty(afterRemove!.Transitions);
    }
}
