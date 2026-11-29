using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Services;

namespace TasksManager.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<ITaskService, TaskService>();
        services.AddScoped<IWorkflowService, WorkflowService>();
        services.AddScoped<IPeopleService, PeopleService>();
        services.AddScoped<IResourceService, ResourceService>();
        services.AddScoped<IQualityService, QualityService>();
        services.AddScoped<IChangeLogService, ChangeLogService>();
        services.AddScoped<ISettingsService, SettingsService>();

        return services;
    }
}
