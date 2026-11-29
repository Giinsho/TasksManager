using TasksManager.Domain.Enums;

namespace TasksManager.Application.DTOs;

public sealed record PersonDto(
    Guid Id,
    string FullName,
    string? Email,
    string? Title,
    string AvatarColor,
    decimal CapacityHoursPerWeek,
    bool IsActive,
    string? IdentityUserId,
    DateTime CreatedAt);

public sealed record SavePersonRequest(
    string FullName,
    string? Email = null,
    string? Title = null,
    string AvatarColor = "#22d3ee",
    decimal CapacityHoursPerWeek = 40m,
    bool IsActive = true);

public sealed record RoleDto(
    Guid Id,
    string Name,
    string Color,
    string? Description,
    int AssignedMemberCount);

public sealed record SaveRoleRequest(
    string Name,
    string Color = "#8b5cf6",
    string? Description = null);

public sealed record ProjectMemberDto(
    Guid Id,
    Guid ProjectId,
    Guid PersonId,
    string PersonName,
    string? PersonTitle,
    string PersonAvatarColor,
    Guid RoleId,
    string RoleName,
    string RoleColor,
    DateTime JoinedAt,
    DateTime? LeftAt,
    int AllocationPercent,
    bool IsActive);

public sealed record AddProjectMemberRequest(
    Guid PersonId,
    Guid RoleId,
    DateTime? JoinedAt = null,
    int AllocationPercent = 100,
    DateTime? LeftAt = null);

public sealed record UpdateProjectMemberRequest(
    Guid RoleId,
    int AllocationPercent,
    DateTime JoinedAt,
    DateTime? LeftAt);

public sealed record PersonActiveProjectAllocationDto(
    Guid ProjectId,
    string ProjectKey,
    string ProjectName,
    string ProjectColor,
    ProjectStatus ProjectStatus,
    string RoleName,
    string RoleColor,
    int AllocationPercent);

public sealed record PersonWorkloadDto(
    Guid PersonId,
    string FullName,
    string? Email,
    string? Title,
    string AvatarColor,
    decimal CapacityHoursPerWeek,
    bool IsActive,
    int TotalAllocationPercent,
    bool IsOverAllocated,
    decimal AllocatedWeeklyHours,
    int OpenTaskCount,
    int OverdueTaskCount,
    decimal OpenEstimatedHours,
    decimal TotalLoggedHours,
    IReadOnlyList<PersonActiveProjectAllocationDto> ActiveProjects);
