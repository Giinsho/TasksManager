using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TasksManager.Application.Interfaces;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;

namespace TasksManager.Infrastructure.Persistence;

public sealed class AuditInterceptor : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false
    };

    private readonly ICurrentUserService _currentUserService;
    private readonly TimeProvider _timeProvider;

    public AuditInterceptor(ICurrentUserService currentUserService, TimeProvider? timeProvider = null)
    {
        _currentUserService = currentUserService;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            AppendAuditLogsSync(eventData.Context);
        }

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            await AppendAuditLogsAsync(eventData.Context, cancellationToken);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void AppendAuditLogsSync(DbContext context)
    {
        var candidates = CollectCandidateEntries(context);
        if (candidates.Count == 0)
        {
            return;
        }

        var unresolvedTaskIds = CollectUnresolvedTaskIds(context, candidates);
        Dictionary<Guid, Guid> taskProjectMap = unresolvedTaskIds.Count == 0
            ? new Dictionary<Guid, Guid>()
            : context.Set<TaskItem>()
                .AsNoTracking()
                .Where(t => unresolvedTaskIds.Contains(t.Id))
                .Select(t => new { t.Id, t.ProjectId })
                .ToDictionary(t => t.Id, t => t.ProjectId);

        EmitChangeLogs(context, candidates, taskProjectMap);
    }

    private async Task AppendAuditLogsAsync(DbContext context, CancellationToken ct)
    {
        var candidates = CollectCandidateEntries(context);
        if (candidates.Count == 0)
        {
            return;
        }

        var unresolvedTaskIds = CollectUnresolvedTaskIds(context, candidates);
        Dictionary<Guid, Guid> taskProjectMap = unresolvedTaskIds.Count == 0
            ? new Dictionary<Guid, Guid>()
            : await context.Set<TaskItem>()
                .AsNoTracking()
                .Where(t => unresolvedTaskIds.Contains(t.Id))
                .Select(t => new { t.Id, t.ProjectId })
                .ToDictionaryAsync(t => t.Id, t => t.ProjectId, ct);

        EmitChangeLogs(context, candidates, taskProjectMap);
    }

    private static List<EntityEntry> CollectCandidateEntries(DbContext context)
    {
        return context.ChangeTracker.Entries()
            .Where(e => e.Entity is IAuditableEntity
                && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
    }

    private static HashSet<Guid> CollectUnresolvedTaskIds(DbContext context, List<EntityEntry> candidates)
    {
        var trackedTaskProjects = context.ChangeTracker.Entries<TaskItem>()
            .ToDictionary(e => e.Entity.Id, e => e.Entity.ProjectId);

        var unresolved = new HashSet<Guid>();
        foreach (var entry in candidates)
        {
            if (entry.Entity is TimeEntry or Comment or TaskDependency)
            {
                if (TryGetLoadedTaskProjectId(entry.Entity) is not null)
                {
                    continue;
                }

                var taskId = GetGuidProperty(entry, "TaskId");
                if (taskId.HasValue && !trackedTaskProjects.ContainsKey(taskId.Value))
                {
                    unresolved.Add(taskId.Value);
                }
            }
        }

        return unresolved;
    }

    private void EmitChangeLogs(
        DbContext context,
        List<EntityEntry> candidates,
        Dictionary<Guid, Guid> dbTaskProjectMap)
    {
        var trackedTaskProjects = context.ChangeTracker.Entries<TaskItem>()
            .ToDictionary(e => e.Entity.Id, e => e.Entity.ProjectId);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var logs = new List<ChangeLog>();

        foreach (var entry in candidates)
        {
            var action = entry.State switch
            {
                EntityState.Added => AuditAction.Created,
                EntityState.Modified => AuditAction.Updated,
                EntityState.Deleted => AuditAction.Deleted,
                _ => throw new InvalidOperationException($"Unexpected entity state '{entry.State}'.")
            };

            var diffs = BuildDiffs(entry);
            if (diffs.Count == 0)
            {
                continue;
            }

            var entityType = entry.Entity.GetType().Name;
            var entityId = ((BaseEntity)entry.Entity).Id.ToString();
            var projectId = ResolveProjectId(entry, trackedTaskProjects, dbTaskProjectMap);
            var diffJson = JsonSerializer.Serialize(diffs, JsonOptions);

            logs.Add(new ChangeLog(
                entityType,
                entityId,
                action,
                diffJson,
                projectId,
                _currentUserService.DisplayName,
                _currentUserService.UserId,
                utcNow));
        }

        if (logs.Count > 0)
        {
            context.Set<ChangeLog>().AddRange(logs);
        }
    }

    private static Dictionary<string, AuditFieldDiff> BuildDiffs(EntityEntry entry)
    {
        var diffs = new Dictionary<string, AuditFieldDiff>(StringComparer.Ordinal);

        foreach (var property in entry.Properties)
        {
            if (property.Metadata.IsPrimaryKey() || property.Metadata.IsShadowProperty())
            {
                continue;
            }

            var propName = property.Metadata.Name;
            var jsonKey = JsonNamingPolicy.CamelCase.ConvertName(propName);

            switch (entry.State)
            {
                case EntityState.Added:
                    if (property.CurrentValue is not null)
                    {
                        diffs[jsonKey] = new AuditFieldDiff(null, NormalizeValue(property.CurrentValue));
                    }
                    break;

                case EntityState.Deleted:
                    if (property.OriginalValue is not null)
                    {
                        diffs[jsonKey] = new AuditFieldDiff(NormalizeValue(property.OriginalValue), null);
                    }
                    break;

                case EntityState.Modified:
                    if (!property.IsModified || propName == "UpdatedAt")
                    {
                        continue;
                    }

                    if (!AreValuesEqual(property.OriginalValue, property.CurrentValue))
                    {
                        diffs[jsonKey] = new AuditFieldDiff(
                            NormalizeValue(property.OriginalValue),
                            NormalizeValue(property.CurrentValue));
                    }
                    break;
            }
        }

        return diffs;
    }

    private static Guid? ResolveProjectId(
        EntityEntry entry,
        Dictionary<Guid, Guid> trackedTaskProjects,
        Dictionary<Guid, Guid> dbTaskProjectMap)
    {
        if (entry.Entity is Project project)
        {
            return project.Id;
        }

        if (entry.Entity is TaskItem or Milestone or ProjectMember or ResourceAllocation
            or RepositoryLink or ProjectNote or TestCase or IssueEntry)
        {
            return GetGuidProperty(entry, "ProjectId");
        }

        if (entry.Entity is TimeEntry or Comment or TaskDependency)
        {
            var navProjectId = TryGetLoadedTaskProjectId(entry.Entity);
            if (navProjectId.HasValue)
            {
                return navProjectId.Value;
            }

            var taskId = GetGuidProperty(entry, "TaskId");
            if (taskId.HasValue)
            {
                if (trackedTaskProjects.TryGetValue(taskId.Value, out var trackedProjectId))
                {
                    return trackedProjectId;
                }

                if (dbTaskProjectMap.TryGetValue(taskId.Value, out var dbProjectId))
                {
                    return dbProjectId;
                }
            }
        }

        return null;
    }

    private static Guid? TryGetLoadedTaskProjectId(object entity)
    {
        return entity switch
        {
            TimeEntry te => te.Task?.ProjectId,
            Comment c => c.Task?.ProjectId,
            TaskDependency td => td.Task?.ProjectId,
            _ => null
        };
    }

    private static Guid? GetGuidProperty(EntityEntry entry, string propertyName)
    {
        var values = entry.State == EntityState.Deleted ? entry.OriginalValues : entry.CurrentValues;
        var raw = values[propertyName];
        return raw is Guid id && id != Guid.Empty ? id : null;
    }

    private static bool AreValuesEqual(object? original, object? current)
    {
        if (original is null && current is null)
        {
            return true;
        }

        if (original is null || current is null)
        {
            return false;
        }

        if (original is DateTime origDt && current is DateTime currDt)
        {
            return UtcDateTime.Normalize(origDt) == UtcDateTime.Normalize(currDt);
        }

        if (original is decimal origDec && current is decimal currDec)
        {
            return origDec == currDec;
        }

        return Equals(original, current);
    }

    private static object? NormalizeValue(object? value)
    {
        return value switch
        {
            null => null,
            Enum e => e.ToString(),
            DateTime dt => UtcDateTime.Normalize(dt).ToString("O"),
            Guid g => g.ToString(),
            _ => value
        };
    }

    private sealed record AuditFieldDiff(
        [property: JsonPropertyName("old")] object? Old,
        [property: JsonPropertyName("new")] object? New);
}
