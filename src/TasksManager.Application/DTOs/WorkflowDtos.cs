using TasksManager.Domain.Enums;

namespace TasksManager.Application.DTOs;

public sealed record WorkflowStageDto(
    Guid Id,
    Guid WorkflowId,
    string Name,
    StageCategory Category,
    string Color,
    int Order,
    int? WipLimit);

public sealed record WorkflowTransitionDto(
    Guid Id,
    Guid WorkflowId,
    Guid FromStageId,
    string FromStageName,
    Guid ToStageId,
    string ToStageName,
    string? Name);

public sealed record WorkflowSummaryDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsTemplate,
    int StageCount,
    int TransitionCount,
    int ProjectCount,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record WorkflowDetailDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsTemplate,
    int ProjectCount,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<WorkflowStageDto> Stages,
    IReadOnlyList<WorkflowTransitionDto> Transitions);

public sealed record SaveWorkflowStageRequest(
    Guid? Id,
    string Name,
    StageCategory Category,
    string Color,
    int Order,
    int? WipLimit);

public sealed record SaveWorkflowTransitionRequest(
    string FromStageName,
    string ToStageName,
    string? Name = null);

public sealed record SaveWorkflowRequest(
    string Name,
    string? Description,
    bool IsTemplate,
    IReadOnlyList<SaveWorkflowStageRequest> Stages,
    IReadOnlyList<SaveWorkflowTransitionRequest> Transitions);

public sealed record WorkflowStageExportDto(
    string? Name,
    StageCategory Category,
    string? Color,
    int Order,
    int? WipLimit);

public sealed record WorkflowTransitionExportDto(
    string? FromStageName,
    string? ToStageName,
    string? Name = null);

public sealed record WorkflowExportDto(
    int? SchemaVersion,
    string? Name,
    string? Description,
    IReadOnlyList<WorkflowStageExportDto>? Stages,
    IReadOnlyList<WorkflowTransitionExportDto>? Transitions);
