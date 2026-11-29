namespace TasksManager.Application.Common;

public sealed class NotFoundException : Exception
{
    public string EntityType { get; }
    public object EntityId { get; }

    public NotFoundException(string entityType, object entityId)
        : base($"{entityType} '{entityId}' was not found.")
    {
        EntityType = entityType;
        EntityId = entityId;
    }
}
