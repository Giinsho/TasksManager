using TasksManager.Application.DTOs;

namespace TasksManager.Application.Interfaces;

public interface IPeopleService
{
    Task<IReadOnlyList<PersonDto>> GetPeopleAsync(bool includeInactive = true, CancellationToken ct = default);
    Task<PersonDto?> GetPersonByIdAsync(Guid personId, CancellationToken ct = default);
    Task<PersonDto> CreatePersonAsync(SavePersonRequest request, CancellationToken ct = default);
    Task<PersonDto> UpdatePersonAsync(Guid personId, SavePersonRequest request, CancellationToken ct = default);
    Task DeletePersonAsync(Guid personId, CancellationToken ct = default);

    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default);
    Task<RoleDto> CreateRoleAsync(SaveRoleRequest request, CancellationToken ct = default);
    Task<RoleDto> UpdateRoleAsync(Guid roleId, SaveRoleRequest request, CancellationToken ct = default);
    Task DeleteRoleAsync(Guid roleId, CancellationToken ct = default);

    Task<IReadOnlyList<ProjectMemberDto>> GetProjectMembersAsync(Guid projectId, bool includeLeft = true, CancellationToken ct = default);
    Task<ProjectMemberDto> AddProjectMemberAsync(Guid projectId, AddProjectMemberRequest request, CancellationToken ct = default);
    Task<ProjectMemberDto> UpdateProjectMemberAsync(Guid memberId, UpdateProjectMemberRequest request, CancellationToken ct = default);
    Task<ProjectMemberDto> LeaveProjectAsync(Guid memberId, DateTime? leftAt = null, CancellationToken ct = default);
    Task RemoveProjectMemberAsync(Guid memberId, CancellationToken ct = default);

    Task<IReadOnlyList<PersonWorkloadDto>> GetPersonWorkloadsAsync(CancellationToken ct = default);
}
