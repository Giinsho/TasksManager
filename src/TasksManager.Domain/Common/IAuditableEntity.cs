namespace TasksManager.Domain.Common;

/// <summary>
/// Marker interface opting an entity into ChangeLog auditing by AuditInterceptor.
/// Implemented by all domain entities except ChangeLog.
/// </summary>
public interface IAuditableEntity
{
}
