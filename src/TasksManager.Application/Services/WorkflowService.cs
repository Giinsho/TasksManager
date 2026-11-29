using TasksManager.Application.Common;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Rules;

namespace TasksManager.Application.Services;

public sealed class WorkflowService : IWorkflowService
{
    private readonly IAppSessionFactory _sessionFactory;
    private readonly IAppReadStore _readStore;
    private readonly TimeProvider _timeProvider;

    public WorkflowService(
        IAppSessionFactory sessionFactory,
        IAppReadStore readStore,
        TimeProvider timeProvider)
    {
        _sessionFactory = sessionFactory;
        _readStore = readStore;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<WorkflowSummaryDto>> GetWorkflowsAsync(CancellationToken ct = default)
        => _readStore.GetWorkflowsAsync(ct);

    public Task<WorkflowDetailDto?> GetWorkflowByIdAsync(Guid workflowId, CancellationToken ct = default)
        => _readStore.GetWorkflowByIdAsync(workflowId, ct);

    public async Task<WorkflowDetailDto> CreateWorkflowAsync(SaveWorkflowRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var spec = ToImportSpec(request);
        WorkflowImportRules.ValidateAndThrow(spec);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var workflow = new Workflow(request.Name, request.Description, request.IsTemplate, utcNow);

        var stageMap = new Dictionary<string, WorkflowStage>(StringComparer.OrdinalIgnoreCase);
        foreach (var stageReq in request.Stages.OrderBy(s => s.Order))
        {
            var stage = new WorkflowStage(
                workflow.Id,
                stageReq.Name,
                stageReq.Category,
                stageReq.Order,
                stageReq.Color,
                stageReq.WipLimit);

            workflow.Stages.Add(stage);
            stageMap[stage.Name] = stage;
        }

        foreach (var transReq in request.Transitions)
        {
            var fromStage = stageMap[transReq.FromStageName.Trim()];
            var toStage = stageMap[transReq.ToStageName.Trim()];
            workflow.AddTransition(fromStage, toStage, transReq.Name);
        }

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        session.Add(workflow);
        await session.SaveChangesAsync(ct);

        return await _readStore.GetWorkflowByIdAsync(workflow.Id, ct)
            ?? throw new NotFoundException(nameof(Workflow), workflow.Id);
    }

    public async Task<WorkflowDetailDto> UpdateWorkflowAsync(Guid workflowId, SaveWorkflowRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var spec = ToImportSpec(request);
        WorkflowImportRules.ValidateAndThrow(spec);

        var seenRequestedIds = new HashSet<Guid>();
        foreach (var stageReq in request.Stages)
        {
            if (stageReq.Id.HasValue && !seenRequestedIds.Add(stageReq.Id.Value))
            {
                throw new DomainValidationException($"Duplicate stage id '{stageReq.Id.Value}'.");
            }
        }

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var workflow = await session.GetWorkflowForUpdateAsync(workflowId, includeStagesAndTransitions: true, ct)
            ?? throw new NotFoundException(nameof(Workflow), workflowId);

        var existingStagesById = workflow.Stages.ToDictionary(s => s.Id);
        var requestedIds = request.Stages
            .Where(s => s.Id.HasValue)
            .Select(s => s.Id!.Value)
            .ToHashSet();

        // Determine stages to remove first and validate none have tasks before any writes.
        var stagesToRemove = workflow.Stages.Where(s => !requestedIds.Contains(s.Id)).ToList();
        foreach (var stageToRemove in stagesToRemove)
        {
            if (await session.StageHasTasksAsync(stageToRemove.Id, ct))
            {
                throw new DomainValidationException(
                    $"Cannot remove stage '{stageToRemove.Name}' because it still has tasks assigned.");
            }
        }

        await session.ExecuteInTransactionAsync(async token =>
        {
            workflow.UpdateDetails(request.Name, request.Description, request.IsTemplate, utcNow);

            if (stagesToRemove.Count > 0)
            {
                var removedStageIds = stagesToRemove.Select(s => s.Id).ToHashSet();
                var orphanedTransitions = workflow.Transitions
                    .Where(t => removedStageIds.Contains(t.FromStageId) || removedStageIds.Contains(t.ToStageId))
                    .ToList();

                foreach (var orphanedTrans in orphanedTransitions)
                {
                    session.Remove(orphanedTrans);
                    workflow.Transitions.Remove(orphanedTrans);
                }

                foreach (var stageToRemove in stagesToRemove)
                {
                    session.Remove(stageToRemove);
                    workflow.Stages.Remove(stageToRemove);
                }

                await session.SaveChangesAsync(token);
            }

            var remainingUpdated = new List<(WorkflowStage Stage, SaveWorkflowStageRequest Request, string OriginalName, string TargetName)>();
            var newStageRequests = new List<SaveWorkflowStageRequest>();

            foreach (var stageReq in request.Stages.OrderBy(s => s.Order))
            {
                if (stageReq.Id.HasValue && existingStagesById.TryGetValue(stageReq.Id.Value, out var existingStage))
                {
                    remainingUpdated.Add((existingStage, stageReq, existingStage.Name, stageReq.Name.Trim()));
                }
                else
                {
                    newStageRequests.Add(stageReq);
                }
            }

            // Detect whether any target stage name (updated or newly added) collides case-insensitively
            // with another remaining stage's current DB name (swaps, rotations, chains, or rename+add).
            var stagesToTempRename = remainingUpdated
                .Where(u => remainingUpdated.Any(other =>
                                other.Stage.Id != u.Stage.Id
                                && string.Equals(other.TargetName, u.OriginalName, StringComparison.OrdinalIgnoreCase))
                            || newStageRequests.Any(newReq =>
                                string.Equals(newReq.Name.Trim(), u.OriginalName, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            if (stagesToTempRename.Count > 0)
            {
                var reservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in remainingUpdated)
                {
                    reservedNames.Add(item.OriginalName);
                    reservedNames.Add(item.TargetName);
                }

                foreach (var newReq in newStageRequests)
                {
                    reservedNames.Add(newReq.Name.Trim());
                }

                foreach (var item in stagesToTempRename)
                {
                    var tempName = $"__tmp_{item.Stage.Id:N}";
                    while (!reservedNames.Add(tempName))
                    {
                        tempName = $"__tmp_{Guid.NewGuid():N}";
                    }

                    item.Stage.Update(
                        tempName,
                        item.Stage.Category,
                        item.Stage.Order,
                        item.Stage.Color,
                        item.Stage.WipLimit);
                }

                await session.SaveChangesAsync(token);
            }

            var stageMap = new Dictionary<string, WorkflowStage>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in remainingUpdated)
            {
                item.Stage.Update(
                    item.TargetName,
                    item.Request.Category,
                    item.Request.Order,
                    item.Request.Color,
                    item.Request.WipLimit);

                stageMap[item.Stage.Name] = item.Stage;
            }

            foreach (var stageReq in newStageRequests)
            {
                var newStage = new WorkflowStage(
                    workflow.Id,
                    stageReq.Name,
                    stageReq.Category,
                    stageReq.Order,
                    stageReq.Color,
                    stageReq.WipLimit);

                session.Add(newStage);
                workflow.Stages.Add(newStage);
                stageMap[newStage.Name] = newStage;
            }

            var desiredTransitions = new Dictionary<(Guid FromId, Guid ToId), string?>();
            foreach (var transReq in request.Transitions)
            {
                var fromStage = stageMap[transReq.FromStageName.Trim()];
                var toStage = stageMap[transReq.ToStageName.Trim()];
                var normalizedName = string.IsNullOrWhiteSpace(transReq.Name) ? null : transReq.Name.Trim();
                desiredTransitions[(fromStage.Id, toStage.Id)] = normalizedName;
            }

            var existingTransitions = workflow.Transitions.ToList();
            foreach (var existingTrans in existingTransitions)
            {
                if (!desiredTransitions.ContainsKey((existingTrans.FromStageId, existingTrans.ToStageId)))
                {
                    session.Remove(existingTrans);
                    workflow.Transitions.Remove(existingTrans);
                }
                else
                {
                    var desiredName = desiredTransitions[(existingTrans.FromStageId, existingTrans.ToStageId)];
                    if (!string.Equals(existingTrans.Name, desiredName, StringComparison.Ordinal))
                    {
                        existingTrans.Name = desiredName;
                    }
                }
            }

            var remainingTransitionKeys = workflow.Transitions
                .Select(t => (t.FromStageId, t.ToStageId))
                .ToHashSet();

            foreach (var ((fromId, toId), name) in desiredTransitions)
            {
                if (!remainingTransitionKeys.Contains((fromId, toId)))
                {
                    var fromStage = stageMap.Values.First(s => s.Id == fromId);
                    var toStage = stageMap.Values.First(s => s.Id == toId);
                    var added = workflow.AddTransition(fromStage, toStage, name);
                    session.Add(added);
                }
            }

            await session.SaveChangesAsync(token);
        }, ct);

        return await _readStore.GetWorkflowByIdAsync(workflow.Id, ct)
            ?? throw new NotFoundException(nameof(Workflow), workflow.Id);
    }

    public async Task DeleteWorkflowAsync(Guid workflowId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var workflow = await session.GetWorkflowForUpdateAsync(workflowId, includeStagesAndTransitions: true, ct)
            ?? throw new NotFoundException(nameof(Workflow), workflowId);

        if (await session.WorkflowHasProjectsAsync(workflowId, ct))
        {
            throw new DomainValidationException("Cannot delete a workflow that is assigned to one or more projects.");
        }

        foreach (var transition in workflow.Transitions.ToList())
        {
            session.Remove(transition);
        }

        foreach (var stage in workflow.Stages.ToList())
        {
            session.Remove(stage);
        }

        session.Remove(workflow);
        await session.SaveChangesAsync(ct);
    }

    public async Task<WorkflowStageDto> AddStageAsync(Guid workflowId, SaveWorkflowStageRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var workflow = await session.GetWorkflowForUpdateAsync(workflowId, includeStagesAndTransitions: true, ct)
            ?? throw new NotFoundException(nameof(Workflow), workflowId);

        var trimmedName = (request.Name ?? string.Empty).Trim();
        if (workflow.Stages.Any(s => string.Equals(s.Name, trimmedName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainValidationException($"A stage named '{trimmedName}' already exists in this workflow.");
        }

        var stage = new WorkflowStage(
            workflowId,
            trimmedName,
            request.Category,
            request.Order,
            request.Color,
            request.WipLimit);

        workflow.Touch(_timeProvider.GetUtcNow().UtcDateTime);
        session.Add(stage);
        await session.SaveChangesAsync(ct);

        return new WorkflowStageDto(stage.Id, stage.WorkflowId, stage.Name, stage.Category, stage.Color, stage.Order, stage.WipLimit);
    }

    public async Task<WorkflowStageDto> UpdateStageAsync(Guid stageId, SaveWorkflowStageRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var stage = await session.GetWorkflowStageForUpdateAsync(stageId, ct)
            ?? throw new NotFoundException(nameof(WorkflowStage), stageId);

        var stages = await session.GetWorkflowStagesAsync(stage.WorkflowId, ct);
        var trimmedName = (request.Name ?? string.Empty).Trim();
        if (stages.Any(s => s.Id != stageId && string.Equals(s.Name, trimmedName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainValidationException($"A stage named '{trimmedName}' already exists in this workflow.");
        }

        stage.Update(trimmedName, request.Category, request.Order, request.Color, request.WipLimit);
        var workflow = await session.GetWorkflowForUpdateAsync(stage.WorkflowId, false, ct);
        workflow?.Touch(_timeProvider.GetUtcNow().UtcDateTime);

        await session.SaveChangesAsync(ct);

        return new WorkflowStageDto(stage.Id, stage.WorkflowId, stage.Name, stage.Category, stage.Color, stage.Order, stage.WipLimit);
    }

    public async Task RemoveStageAsync(Guid stageId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var stage = await session.GetWorkflowStageForUpdateAsync(stageId, ct)
            ?? throw new NotFoundException(nameof(WorkflowStage), stageId);

        if (await session.StageHasTasksAsync(stageId, ct))
        {
            throw new DomainValidationException($"Cannot remove stage '{stage.Name}' because tasks are currently assigned to it.");
        }

        var workflowStages = await session.GetWorkflowStagesAsync(stage.WorkflowId, ct);
        if (workflowStages.Count <= 1)
        {
            throw new DomainValidationException("A workflow must retain at least one stage.");
        }

        await session.RemoveTransitionsForStageAsync(stageId, ct);
        session.Remove(stage);

        var workflow = await session.GetWorkflowForUpdateAsync(stage.WorkflowId, false, ct);
        workflow?.Touch(_timeProvider.GetUtcNow().UtcDateTime);

        await session.SaveChangesAsync(ct);
    }

    public async Task SetTransitionAsync(
        Guid workflowId,
        Guid fromStageId,
        Guid toStageId,
        bool allowed,
        string? name = null,
        CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var workflow = await session.GetWorkflowForUpdateAsync(workflowId, false, ct)
            ?? throw new NotFoundException(nameof(Workflow), workflowId);

        var fromStage = await session.GetWorkflowStageForUpdateAsync(fromStageId, ct)
            ?? throw new NotFoundException(nameof(WorkflowStage), fromStageId);
        var toStage = await session.GetWorkflowStageForUpdateAsync(toStageId, ct)
            ?? throw new NotFoundException(nameof(WorkflowStage), toStageId);

        var existing = await session.GetWorkflowTransitionAsync(workflowId, fromStageId, toStageId, ct);
        if (allowed)
        {
            if (existing is null)
            {
                var transition = workflow.AddTransition(fromStage, toStage, name);
                session.Add(transition);
            }
            else
            {
                existing.Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
            }
        }
        else if (existing is not null)
        {
            session.Remove(existing);
        }

        workflow.Touch(_timeProvider.GetUtcNow().UtcDateTime);
        await session.SaveChangesAsync(ct);
    }

    public async Task<WorkflowDetailDto> CloneWorkflowAsync(Guid workflowId, string? newName = null, CancellationToken ct = default)
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var workflow = await session.GetWorkflowForUpdateAsync(workflowId, includeStagesAndTransitions: true, ct)
            ?? throw new NotFoundException(nameof(Workflow), workflowId);

        var clone = workflow.Clone(newName, utcNow);
        session.Add(clone);
        await session.SaveChangesAsync(ct);

        return await _readStore.GetWorkflowByIdAsync(clone.Id, ct)
            ?? throw new NotFoundException(nameof(Workflow), clone.Id);
    }

    public async Task<string> ExportWorkflowJsonAsync(Guid workflowId, CancellationToken ct = default)
    {
        var dto = await _readStore.GetWorkflowForExportAsync(workflowId, ct)
            ?? throw new NotFoundException(nameof(Workflow), workflowId);

        return WorkflowJsonSerializer.Serialize(dto);
    }

    public WorkflowValidationResult ValidateImportJson(string json)
        => WorkflowJsonSerializer.DeserializeAndValidate(json).Validation;

    public async Task<WorkflowDetailDto> ImportWorkflowJsonAsync(string json, string? overrideName = null, CancellationToken ct = default)
    {
        var (validation, spec) = WorkflowJsonSerializer.DeserializeAndValidate(json);
        if (!validation.IsValid || spec is null)
        {
            throw new DomainValidationException(validation.Errors);
        }

        var effectiveName = string.IsNullOrWhiteSpace(overrideName)
            ? spec.Name!
            : overrideName.Trim();

        var effectiveSpec = spec with { Name = effectiveName };
        WorkflowImportRules.ValidateAndThrow(effectiveSpec);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var workflow = new Workflow(effectiveSpec.Name!, effectiveSpec.Description, isTemplate: true, utcNow);

        var stageByName = new Dictionary<string, WorkflowStage>(StringComparer.OrdinalIgnoreCase);
        foreach (var stageSpec in effectiveSpec.Stages!.OrderBy(s => s.Order))
        {
            var stage = new WorkflowStage(
                workflow.Id,
                stageSpec.Name!.Trim(),
                stageSpec.Category,
                stageSpec.Order,
                stageSpec.Color!.Trim(),
                stageSpec.WipLimit);

            workflow.Stages.Add(stage);
            stageByName[stage.Name] = stage;
        }

        if (effectiveSpec.Transitions is not null)
        {
            foreach (var transSpec in effectiveSpec.Transitions)
            {
                var fromStage = stageByName[transSpec.FromStageName!.Trim()];
                var toStage = stageByName[transSpec.ToStageName!.Trim()];
                workflow.AddTransition(fromStage, toStage, transSpec.Name);
            }
        }

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        session.Add(workflow);
        await session.SaveChangesAsync(ct);

        return await _readStore.GetWorkflowByIdAsync(workflow.Id, ct)
            ?? throw new NotFoundException(nameof(Workflow), workflow.Id);
    }

    private static WorkflowImportSpec ToImportSpec(SaveWorkflowRequest request)
    {
        var stages = request.Stages
            .Select(s => new WorkflowStageSpec(s.Name, s.Category, s.Color, s.Order, s.WipLimit))
            .ToList();

        var transitions = request.Transitions
            .Select(t => new WorkflowTransitionSpec(t.FromStageName, t.ToStageName, t.Name))
            .ToList();

        return new WorkflowImportSpec(
            WorkflowImportRules.SupportedSchemaVersion,
            request.Name,
            request.Description,
            stages,
            transitions);
    }
}
