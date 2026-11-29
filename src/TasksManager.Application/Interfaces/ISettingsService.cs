using TasksManager.Application.DTOs;

namespace TasksManager.Application.Interfaces;

public interface ISettingsService
{
    Task<WorkspaceSettingsSummaryDto> GetSettingsSummaryAsync(CancellationToken ct = default);
    Task ResetDemoDataAsync(CancellationToken ct = default);
}
