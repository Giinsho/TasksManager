using TasksManager.Application.Common;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;

namespace TasksManager.Application.Services;

public sealed class PeopleService : IPeopleService
{
    private readonly IAppSessionFactory _sessionFactory;
    private readonly IAppReadStore _readStore;
    private readonly TimeProvider _timeProvider;

    public PeopleService(
        IAppSessionFactory sessionFactory,
        IAppReadStore readStore,
        TimeProvider timeProvider)
    {
        _sessionFactory = sessionFactory;
        _readStore = readStore;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<PersonDto>> GetPeopleAsync(bool includeInactive = true, CancellationToken ct = default)
        => _readStore.GetPeopleAsync(includeInactive, ct);

    public Task<PersonDto?> GetPersonByIdAsync(Guid personId, CancellationToken ct = default)
        => _readStore.GetPersonByIdAsync(personId, ct);

    public async Task<PersonDto> CreatePersonAsync(SavePersonRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var person = new Person(
            request.FullName,
            request.Email,
            request.Title,
            request.AvatarColor,
            request.CapacityHoursPerWeek,
            request.IsActive,
            identityUserId: null,
            utcNow: utcNow);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        if (!string.IsNullOrWhiteSpace(person.Email) && await session.PersonEmailExistsAsync(person.Email, null, ct))
        {
            throw new DomainValidationException($"A person with email '{person.Email}' already exists.");
        }

        session.Add(person);
        await session.SaveChangesAsync(ct);

        return await _readStore.GetPersonByIdAsync(person.Id, ct)
            ?? throw new NotFoundException(nameof(Person), person.Id);
    }

    public async Task<PersonDto> UpdatePersonAsync(Guid personId, SavePersonRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var person = await session.GetPersonForUpdateAsync(personId, ct)
            ?? throw new NotFoundException(nameof(Person), personId);

        var normalizedEmail = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        if (normalizedEmail is not null && await session.PersonEmailExistsAsync(normalizedEmail, personId, ct))
        {
            throw new DomainValidationException($"A person with email '{normalizedEmail}' already exists.");
        }

        person.Update(
            request.FullName,
            normalizedEmail,
            request.Title,
            request.AvatarColor,
            request.CapacityHoursPerWeek,
            request.IsActive);

        await session.SaveChangesAsync(ct);

        return await _readStore.GetPersonByIdAsync(person.Id, ct)
            ?? throw new NotFoundException(nameof(Person), person.Id);
    }

    public async Task DeletePersonAsync(Guid personId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var person = await session.GetPersonForUpdateAsync(personId, ct)
            ?? throw new NotFoundException(nameof(Person), personId);

        session.Remove(person);
        await session.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default)
        => _readStore.GetRolesAsync(ct);

    public async Task<RoleDto> CreateRoleAsync(SaveRoleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var role = new Role(request.Name, request.Color, request.Description);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        if (await session.RoleNameExistsAsync(role.Name, null, ct))
        {
            throw new DomainValidationException($"A role named '{role.Name}' already exists.");
        }

        session.Add(role);
        await session.SaveChangesAsync(ct);

        return new RoleDto(role.Id, role.Name, role.Color, role.Description, 0);
    }

    public async Task<RoleDto> UpdateRoleAsync(Guid roleId, SaveRoleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var role = await session.GetRoleForUpdateAsync(roleId, ct)
            ?? throw new NotFoundException(nameof(Role), roleId);

        var trimmedName = (request.Name ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(trimmedName) && await session.RoleNameExistsAsync(trimmedName, roleId, ct))
        {
            throw new DomainValidationException($"A role named '{trimmedName}' already exists.");
        }

        role.Update(trimmedName, request.Color, request.Description);
        await session.SaveChangesAsync(ct);

        var roles = await _readStore.GetRolesAsync(ct);
        return roles.First(r => r.Id == role.Id);
    }

    public async Task DeleteRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var role = await session.GetRoleForUpdateAsync(roleId, ct)
            ?? throw new NotFoundException(nameof(Role), roleId);

        if (await session.RoleHasMembersAsync(roleId, ct))
        {
            throw new DomainValidationException($"Cannot delete role '{role.Name}' because it is assigned to project members.");
        }

        session.Remove(role);
        await session.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<ProjectMemberDto>> GetProjectMembersAsync(Guid projectId, bool includeLeft = true, CancellationToken ct = default)
        => _readStore.GetProjectMembersAsync(projectId, includeLeft, ct);

    public async Task<ProjectMemberDto> AddProjectMemberAsync(Guid projectId, AddProjectMemberRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var joinedAt = request.JoinedAt ?? utcNow;

        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        if (!await session.ProjectExistsAsync(projectId, ct))
        {
            throw new NotFoundException(nameof(Project), projectId);
        }

        if (!await session.PersonExistsAsync(request.PersonId, ct))
        {
            throw new NotFoundException(nameof(Person), request.PersonId);
        }

        if (!await session.RoleExistsAsync(request.RoleId, ct))
        {
            throw new NotFoundException(nameof(Role), request.RoleId);
        }

        if (!request.LeftAt.HasValue && await session.HasActiveMembershipAsync(projectId, request.PersonId, null, ct))
        {
            throw new DomainValidationException("This person is already an active member of the project.");
        }

        var member = ProjectMember.Join(
            projectId,
            request.PersonId,
            request.RoleId,
            joinedAt,
            request.AllocationPercent,
            request.LeftAt);

        session.Add(member);
        await session.SaveChangesAsync(ct);

        var members = await _readStore.GetProjectMembersAsync(projectId, includeLeft: true, ct);
        return members.First(m => m.Id == member.Id);
    }

    public async Task<ProjectMemberDto> UpdateProjectMemberAsync(Guid memberId, UpdateProjectMemberRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var member = await session.GetProjectMemberForUpdateAsync(memberId, ct)
            ?? throw new NotFoundException(nameof(ProjectMember), memberId);

        if (!await session.RoleExistsAsync(request.RoleId, ct))
        {
            throw new NotFoundException(nameof(Role), request.RoleId);
        }

        if (!request.LeftAt.HasValue && await session.HasActiveMembershipAsync(member.ProjectId, member.PersonId, memberId, ct))
        {
            throw new DomainValidationException("This person already has another active membership in the project.");
        }

        member.UpdateRole(request.RoleId);
        member.UpdateAllocation(request.AllocationPercent);
        member.UpdateDates(request.JoinedAt, request.LeftAt);

        await session.SaveChangesAsync(ct);

        var members = await _readStore.GetProjectMembersAsync(member.ProjectId, includeLeft: true, ct);
        return members.First(m => m.Id == member.Id);
    }

    public async Task<ProjectMemberDto> LeaveProjectAsync(Guid memberId, DateTime? leftAt = null, CancellationToken ct = default)
    {
        var effectiveLeftAt = leftAt ?? _timeProvider.GetUtcNow().UtcDateTime;

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var member = await session.GetProjectMemberForUpdateAsync(memberId, ct)
            ?? throw new NotFoundException(nameof(ProjectMember), memberId);

        member.Leave(effectiveLeftAt);
        await session.SaveChangesAsync(ct);

        var members = await _readStore.GetProjectMembersAsync(member.ProjectId, includeLeft: true, ct);
        return members.First(m => m.Id == member.Id);
    }

    public async Task RemoveProjectMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var member = await session.GetProjectMemberForUpdateAsync(memberId, ct)
            ?? throw new NotFoundException(nameof(ProjectMember), memberId);

        session.Remove(member);
        await session.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<PersonWorkloadDto>> GetPersonWorkloadsAsync(CancellationToken ct = default)
        => _readStore.GetPersonWorkloadsAsync(_timeProvider.GetUtcNow().UtcDateTime, ct);
}
