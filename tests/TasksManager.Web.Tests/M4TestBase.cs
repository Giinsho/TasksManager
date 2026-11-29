using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Infrastructure.Persistence;
using TasksManager.Web.Components.Pages;
using TasksManager.Web.Services;

namespace TasksManager.Web.Tests;

/// <summary>
/// Shared bUnit test base for Milestone 4 interactive component and end-to-end tests.
/// Runs against real Application + Infrastructure services and an isolated per-test SQLite database.
/// </summary>
public abstract class M4TestBase : PageTestBase
{
    private readonly string? _resolvedDbPath;

    protected M4TestBase()
    {
        using var db = DbFactory.CreateDbContext();
        _resolvedDbPath = db.Database.GetDbConnection().DataSource;
    }

    protected IDbContextFactory<AppDbContext> DbFactory => Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
    protected IProjectService ProjectService => Services.GetRequiredService<IProjectService>();
    protected ITaskService TaskService => Services.GetRequiredService<ITaskService>();
    protected IPeopleService PeopleService => Services.GetRequiredService<IPeopleService>();
    protected IResourceService ResourceService => Services.GetRequiredService<IResourceService>();
    protected IWorkflowService WorkflowService => Services.GetRequiredService<IWorkflowService>();
    protected IQualityService QualityService => Services.GetRequiredService<IQualityService>();
    protected IChangeLogService ChangeLogService => Services.GetRequiredService<IChangeLogService>();
    protected IToastService ToastService => Services.GetRequiredService<IToastService>();
    protected NavigationManager NavManager => Services.GetRequiredService<NavigationManager>();

    protected async Task<ProjectCardDto> GetProjectAsync(string key)
    {
        var projects = await ProjectService.GetProjectsAsync(includeArchived: true);
        return projects.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Seeded or test project '{key}' was not found.");
    }

    protected async Task<TaskListItemDto> GetTaskByTitleAsync(Guid projectId, string titleContains)
    {
        var tasks = await TaskService.GetTaskListAsync(projectId);
        return tasks.FirstOrDefault(t => string.Equals(t.Title, titleContains, StringComparison.OrdinalIgnoreCase))
            ?? tasks.FirstOrDefault(t => t.Title.Contains(titleContains, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Task matching '{titleContains}' in project '{projectId}' was not found.");
    }

    protected async Task<WorkflowStageDto> GetStageByNameAsync(Guid workflowId, string name)
    {
        var workflow = await WorkflowService.GetWorkflowByIdAsync(workflowId)
            ?? throw new InvalidOperationException($"Workflow '{workflowId}' was not found.");
        return workflow.Stages.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Stage '{name}' in workflow '{workflow.Name}' was not found.");
    }

    protected async Task<PersonDto> GetPersonByNameAsync(string fullName)
    {
        var people = await PeopleService.GetPeopleAsync(includeInactive: true);
        return people.FirstOrDefault(p => string.Equals(p.FullName, fullName, StringComparison.OrdinalIgnoreCase))
            ?? people.FirstOrDefault(p => p.FullName.Contains(fullName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Person '{fullName}' was not found.");
    }

    protected async Task<RoleDto> GetRoleByNameAsync(string name)
    {
        var roles = await PeopleService.GetRolesAsync();
        return roles.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Role '{name}' was not found.");
    }

    protected async Task<WorkflowDetailDto> GetWorkflowByNameAsync(string name)
    {
        var workflows = await WorkflowService.GetWorkflowsAsync();
        var summary = workflows.FirstOrDefault(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Workflow '{name}' was not found.");
        return await WorkflowService.GetWorkflowByIdAsync(summary.Id)
            ?? throw new InvalidOperationException($"Workflow '{summary.Id}' could not be loaded.");
    }

    protected async Task<ResourceUtilizationDto> GetResourceByNameAsync(string name)
    {
        var resources = await ResourceService.GetResourcesWithUtilizationAsync();
        return resources.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? resources.FirstOrDefault(r => r.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Resource '{name}' was not found.");
    }

    protected async Task<MilestoneDto> GetMilestoneByNameAsync(Guid projectId, string name)
    {
        var milestones = await ProjectService.GetMilestonesAsync(projectId);
        return milestones.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? milestones.FirstOrDefault(m => m.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Milestone '{name}' in project '{projectId}' was not found.");
    }

    protected static void DragAndDrop(IElement card, IElement targetColumn)
    {
        card.DragStart();
        targetColumn.DragOver();
        targetColumn.Drop();
        card.DragEnd();
    }

    protected static Task WaitForAssertionAsync<TComponent>(
        IRenderedComponent<TComponent> cut,
        Action assertion,
        TimeSpan? timeout = null) where TComponent : IComponent
    {
        cut.WaitForAssertion(assertion, timeout ?? TimeSpan.FromSeconds(10));
        return Task.CompletedTask;
    }

    protected static void WaitForState<TComponent>(
        IRenderedComponent<TComponent> cut,
        Func<bool> predicate,
        TimeSpan? timeout = null) where TComponent : IComponent
    {
        cut.WaitForState(predicate, timeout ?? TimeSpan.FromSeconds(10));
    }

    protected IRenderedComponent<ProjectDetail> RenderProjectDetail(
        Guid projectId,
        string? tab = null,
        int workspaceVersion = 0)
    {
        var url = tab is null
            ? $"/projects/{projectId}"
            : $"/projects/{projectId}?tab={Uri.EscapeDataString(tab)}";
        NavManager.NavigateTo(url);

        var cut = Render<ProjectDetail>(p =>
        {
            p.Add(x => x.Id, projectId);
            p.AddCascadingValue("WorkspaceVersion", workspaceVersion);
        });

        WaitForState(cut, () => cut.FindAll("[data-testid=empty-state]").Count > 0 || cut.FindAll("[data-tab=overview]").Count > 0);
        return cut;
    }

    protected static IElement FindDialog<T>(IRenderedComponent<T> cut, string title) where T : IComponent =>
        cut.Find($"[role='dialog'][aria-label='{title}']");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && !string.IsNullOrWhiteSpace(_resolvedDbPath))
        {
            TryDeleteFile(_resolvedDbPath + "-wal");
            TryDeleteFile(_resolvedDbPath + "-shm");
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
