using TasksManager.Domain.Enums;

namespace TasksManager.Application.DTOs;

public sealed record ResourceDto(
    Guid Id,
    string Name,
    ResourceType Type,
    decimal Capacity,
    string Unit,
    decimal CostPerUnit,
    string? Notes);

public sealed record ResourceUtilizationDto(
    Guid Id,
    string Name,
    ResourceType Type,
    decimal Capacity,
    string Unit,
    decimal CostPerUnit,
    string? Notes,
    decimal TotalAllocatedAmount,
    decimal RemainingCapacity,
    decimal UtilizationPercent,
    bool IsOverAllocated,
    decimal TotalEstimatedCost,
    int ActiveAllocationCount);

public sealed record SaveResourceRequest(
    string Name,
    ResourceType Type,
    decimal Capacity,
    string Unit,
    decimal CostPerUnit = 0m,
    string? Notes = null);

public sealed record ResourceAllocationDto(
    Guid Id,
    Guid ProjectId,
    string ProjectKey,
    string ProjectName,
    Guid ResourceId,
    string ResourceName,
    ResourceType ResourceType,
    string ResourceUnit,
    decimal ResourceCapacity,
    decimal ResourceCostPerUnit,
    decimal AllocatedAmount,
    decimal EstimatedCost,
    DateTime? StartDate,
    DateTime? EndDate,
    string? Notes);

public sealed record SaveResourceAllocationRequest(
    Guid ResourceId,
    decimal AllocatedAmount,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? Notes = null);
