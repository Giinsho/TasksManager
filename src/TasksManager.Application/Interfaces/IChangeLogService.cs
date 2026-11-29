using TasksManager.Application.DTOs;

namespace TasksManager.Application.Interfaces;

public interface IChangeLogService
{
    Task<IReadOnlyList<ChangeLogDto>> GetProjectHistoryAsync(Guid projectId, int take = 50, CancellationToken ct = default);
    Task<IReadOnlyList<ChangeLogDto>> GetEntityHistoryAsync(string entityType, string entityId, int take = 50, CancellationToken ct = default);
    Task<IReadOnlyList<ChangeLogDto>> GetRecentActivityAsync(int take = 20, CancellationToken ct = default);
}
