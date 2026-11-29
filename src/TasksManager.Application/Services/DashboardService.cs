using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;

namespace TasksManager.Application.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly IAppReadStore _readStore;
    private readonly TimeProvider _timeProvider;

    public DashboardService(IAppReadStore readStore, TimeProvider timeProvider)
    {
        _readStore = readStore;
        _timeProvider = timeProvider;
    }

    public Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default)
        => _readStore.GetDashboardAsync(_timeProvider.GetUtcNow().UtcDateTime, ct);

    public Task<GlobalSearchResultDto> SearchAsync(string query, int maxPerGroup = 8, CancellationToken ct = default)
    {
        var normalized = query?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(normalized))
        {
            return Task.FromResult(new GlobalSearchResultDto(string.Empty, [], [], [], []));
        }

        var clamped = Math.Clamp(maxPerGroup, 1, 50);
        return _readStore.SearchAsync(normalized, clamped, ct);
    }
}
