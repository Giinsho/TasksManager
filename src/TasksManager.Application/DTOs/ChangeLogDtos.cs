using TasksManager.Domain.Enums;

namespace TasksManager.Application.DTOs;

public sealed record FieldDiffItemDto(
    string FieldName,
    string? OldValue,
    string? NewValue);

public sealed record ChangeLogDto(
    Guid Id,
    string EntityType,
    string EntityId,
    Guid? ProjectId,
    string? ProjectKey,
    string? ProjectName,
    AuditAction Action,
    DateTime Timestamp,
    string? ActorName,
    string? ActorId,
    IReadOnlyList<FieldDiffItemDto> FieldDiffs,
    string RawFieldDiffJson,
    string Summary);
