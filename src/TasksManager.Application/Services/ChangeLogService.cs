using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;

namespace TasksManager.Application.Services;

public sealed class ChangeLogService : IChangeLogService
{
    private readonly IAppReadStore _readStore;

    public ChangeLogService(IAppReadStore readStore)
    {
        _readStore = readStore;
    }

    public Task<IReadOnlyList<ChangeLogDto>> GetProjectHistoryAsync(Guid projectId, int take = 50, CancellationToken ct = default)
        => _readStore.GetProjectHistoryAsync(projectId, Math.Clamp(take, 1, 500), ct);

    public Task<IReadOnlyList<ChangeLogDto>> GetEntityHistoryAsync(string entityType, string entityId, int take = 50, CancellationToken ct = default)
        => _readStore.GetEntityHistoryAsync(entityType, entityId, Math.Clamp(take, 1, 500), ct);

    public Task<IReadOnlyList<ChangeLogDto>> GetRecentActivityAsync(int take = 20, CancellationToken ct = default)
        => _readStore.GetRecentActivityAsync(Math.Clamp(take, 1, 200), ct);
}
