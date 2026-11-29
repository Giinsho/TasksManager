using TasksManager.Application.DTOs;

namespace TasksManager.Application.Interfaces;

public interface IResourceService
{
    Task<IReadOnlyList<ResourceUtilizationDto>> GetResourcesWithUtilizationAsync(CancellationToken ct = default);
    Task<ResourceDto> CreateResourceAsync(SaveResourceRequest request, CancellationToken ct = default);
    Task<ResourceDto> UpdateResourceAsync(Guid resourceId, SaveResourceRequest request, CancellationToken ct = default);
    Task DeleteResourceAsync(Guid resourceId, CancellationToken ct = default);

    Task<IReadOnlyList<ResourceAllocationDto>> GetProjectAllocationsAsync(Guid projectId, CancellationToken ct = default);
    Task<ResourceAllocationDto> AllocateResourceAsync(Guid projectId, SaveResourceAllocationRequest request, CancellationToken ct = default);
    Task<ResourceAllocationDto> UpdateAllocationAsync(Guid allocationId, SaveResourceAllocationRequest request, CancellationToken ct = default);
    Task DeleteAllocationAsync(Guid allocationId, CancellationToken ct = default);
}
