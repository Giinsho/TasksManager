using TasksManager.Application.DTOs;

namespace TasksManager.Application.Interfaces;

public interface IDashboardService
{
    Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default);
    Task<GlobalSearchResultDto> SearchAsync(string query, int maxPerGroup = 8, CancellationToken ct = default);
}
