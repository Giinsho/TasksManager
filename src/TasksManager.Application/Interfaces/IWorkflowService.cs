using TasksManager.Application.DTOs;
using TasksManager.Domain.Rules;

namespace TasksManager.Application.Interfaces;

public interface IWorkflowService
{
    Task<IReadOnlyList<WorkflowSummaryDto>> GetWorkflowsAsync(CancellationToken ct = default);
    Task<WorkflowDetailDto?> GetWorkflowByIdAsync(Guid workflowId, CancellationToken ct = default);
    Task<WorkflowDetailDto> CreateWorkflowAsync(SaveWorkflowRequest request, CancellationToken ct = default);
    Task<WorkflowDetailDto> UpdateWorkflowAsync(Guid workflowId, SaveWorkflowRequest request, CancellationToken ct = default);
    Task DeleteWorkflowAsync(Guid workflowId, CancellationToken ct = default);

    Task<WorkflowStageDto> AddStageAsync(Guid workflowId, SaveWorkflowStageRequest request, CancellationToken ct = default);
    Task<WorkflowStageDto> UpdateStageAsync(Guid stageId, SaveWorkflowStageRequest request, CancellationToken ct = default);
    Task RemoveStageAsync(Guid stageId, CancellationToken ct = default);

    Task SetTransitionAsync(Guid workflowId, Guid fromStageId, Guid toStageId, bool allowed, string? name = null, CancellationToken ct = default);

    Task<WorkflowDetailDto> CloneWorkflowAsync(Guid workflowId, string? newName = null, CancellationToken ct = default);
    Task<string> ExportWorkflowJsonAsync(Guid workflowId, CancellationToken ct = default);
    WorkflowValidationResult ValidateImportJson(string json);
    Task<WorkflowDetailDto> ImportWorkflowJsonAsync(string json, string? overrideName = null, CancellationToken ct = default);
}
