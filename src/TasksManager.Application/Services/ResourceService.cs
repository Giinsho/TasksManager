using TasksManager.Application.Common;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;

namespace TasksManager.Application.Services;

public sealed class ResourceService : IResourceService
{
    private readonly IAppSessionFactory _sessionFactory;
    private readonly IAppReadStore _readStore;

    public ResourceService(IAppSessionFactory sessionFactory, IAppReadStore readStore)
    {
        _sessionFactory = sessionFactory;
        _readStore = readStore;
    }

    public Task<IReadOnlyList<ResourceUtilizationDto>> GetResourcesWithUtilizationAsync(CancellationToken ct = default)
        => _readStore.GetResourcesWithUtilizationAsync(ct);

    public async Task<ResourceDto> CreateResourceAsync(SaveResourceRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resource = new Resource(
            request.Name,
            request.Type,
            request.Capacity,
            request.Unit,
            request.CostPerUnit,
            request.Notes);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        session.Add(resource);
        await session.SaveChangesAsync(ct);

        return new ResourceDto(
            resource.Id,
            resource.Name,
            resource.Type,
            resource.Capacity,
            resource.Unit,
            resource.CostPerUnit,
            resource.Notes);
    }

    public async Task<ResourceDto> UpdateResourceAsync(Guid resourceId, SaveResourceRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var resource = await session.GetResourceForUpdateAsync(resourceId, ct)
            ?? throw new NotFoundException(nameof(Resource), resourceId);

        resource.Update(
            request.Name,
            request.Type,
            request.Capacity,
            request.Unit,
            request.CostPerUnit,
            request.Notes);

        await session.SaveChangesAsync(ct);

        return new ResourceDto(
            resource.Id,
            resource.Name,
            resource.Type,
            resource.Capacity,
            resource.Unit,
            resource.CostPerUnit,
            resource.Notes);
    }

    public async Task DeleteResourceAsync(Guid resourceId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var resource = await session.GetResourceForUpdateAsync(resourceId, ct)
            ?? throw new NotFoundException(nameof(Resource), resourceId);

        if (await session.ResourceHasAllocationsAsync(resourceId, ct))
        {
            throw new DomainValidationException($"Cannot delete resource '{resource.Name}' while it has project allocations.");
        }

        session.Remove(resource);
        await session.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<ResourceAllocationDto>> GetProjectAllocationsAsync(Guid projectId, CancellationToken ct = default)
        => _readStore.GetProjectAllocationsAsync(projectId, ct);

    public async Task<ResourceAllocationDto> AllocateResourceAsync(Guid projectId, SaveResourceAllocationRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        if (!await session.ProjectExistsAsync(projectId, ct))
        {
            throw new NotFoundException(nameof(Project), projectId);
        }

        if (!await session.ResourceExistsAsync(request.ResourceId, ct))
        {
            throw new NotFoundException(nameof(Resource), request.ResourceId);
        }

        var allocation = new ResourceAllocation(
            projectId,
            request.ResourceId,
            request.AllocatedAmount,
            request.StartDate,
            request.EndDate,
            request.Notes);

        session.Add(allocation);
        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetProjectAllocationsAsync(projectId, ct);
        return list.First(a => a.Id == allocation.Id);
    }

    public async Task<ResourceAllocationDto> UpdateAllocationAsync(Guid allocationId, SaveResourceAllocationRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var allocation = await session.GetResourceAllocationForUpdateAsync(allocationId, ct)
            ?? throw new NotFoundException(nameof(ResourceAllocation), allocationId);

        allocation.Update(request.AllocatedAmount, request.StartDate, request.EndDate, request.Notes);
        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetProjectAllocationsAsync(allocation.ProjectId, ct);
        return list.First(a => a.Id == allocation.Id);
    }

    public async Task DeleteAllocationAsync(Guid allocationId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var allocation = await session.GetResourceAllocationForUpdateAsync(allocationId, ct)
            ?? throw new NotFoundException(nameof(ResourceAllocation), allocationId);

        session.Remove(allocation);
        await session.SaveChangesAsync(ct);
    }
}
