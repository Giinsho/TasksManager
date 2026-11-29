using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Domain.Entities;

public class ChangeLog : BaseEntity
{
    public string EntityType { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public Guid? ProjectId { get; private set; }
    public AuditAction Action { get; private set; }
    public string FieldDiffJson { get; private set; } = "{}";
    public DateTime Timestamp { get; private set; }
    public string? ActorName { get; private set; }
    public string? ActorId { get; private set; }

    private ChangeLog()
    {
    }

    public ChangeLog(
        string entityType,
        string entityId,
        AuditAction action,
        string fieldDiffJson,
        Guid? projectId = null,
        string? actorName = null,
        string? actorId = null,
        DateTime? utcNow = null)
    {
        if (string.IsNullOrWhiteSpace(entityType))
        {
            throw new DomainValidationException("EntityType is required.");
        }

        if (string.IsNullOrWhiteSpace(entityId))
        {
            throw new DomainValidationException("EntityId is required.");
        }

        if (!Enum.IsDefined(action))
        {
            throw new DomainValidationException($"Invalid AuditAction value '{(int)action}'.");
        }

        EntityType = entityType.Trim();
        EntityId = entityId.Trim();
        Action = action;
        FieldDiffJson = string.IsNullOrWhiteSpace(fieldDiffJson) ? "{}" : fieldDiffJson;
        ProjectId = projectId;
        ActorName = string.IsNullOrWhiteSpace(actorName) ? null : actorName.Trim();
        ActorId = string.IsNullOrWhiteSpace(actorId) ? null : actorId.Trim();
        Timestamp = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }
}
