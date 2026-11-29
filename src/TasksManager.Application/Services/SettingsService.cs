using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;

namespace TasksManager.Application.Services;

public sealed class SettingsService : ISettingsService
{
    private readonly IAppSessionFactory _sessionFactory;
    private readonly IAppReadStore _readStore;
    private readonly ICurrentUserService _currentUserService;

    public SettingsService(
        IAppSessionFactory sessionFactory,
        IAppReadStore readStore,
        ICurrentUserService currentUserService)
    {
        _sessionFactory = sessionFactory;
        _readStore = readStore;
        _currentUserService = currentUserService;
    }

    public Task<WorkspaceSettingsSummaryDto> GetSettingsSummaryAsync(CancellationToken ct = default)
        => _readStore.GetSettingsSummaryAsync(
            _currentUserService.DisplayName,
            _currentUserService.IsAuthenticated,
            ct);

    public async Task ResetDemoDataAsync(CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        await session.ResetAndSeedDemoDataAsync(ct);
    }
}
