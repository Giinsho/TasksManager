using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Infrastructure.Identity;
using TasksManager.Infrastructure.Persistence;
using TasksManager.Infrastructure.Stores;

namespace TasksManager.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICurrentUserService, SingleUserCurrentUserService>();
        services.TryAddSingleton<AuditInterceptor>();

        services.AddDbContextFactory<AppDbContext>((sp, options) =>
        {
            var auditInterceptor = sp.GetRequiredService<AuditInterceptor>();
            options.UseSqlite(connectionString);
            options.AddInterceptors(auditInterceptor);
        });

        services.AddScoped<IAppSessionFactory, AppSessionFactory>();
        services.AddScoped<IAppReadStore, AppReadStore>();

        return services;
    }
}
