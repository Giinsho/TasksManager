using TasksManager.Application.Common;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Services;

public sealed class ProjectService : IProjectService
{
    private readonly IAppSessionFactory _sessionFactory;
    private readonly IAppReadStore _readStore;
    private readonly TimeProvider _timeProvider;

    public ProjectService(
        IAppSessionFactory sessionFactory,
        IAppReadStore readStore,
        TimeProvider timeProvider)
    {
        _sessionFactory = sessionFactory;
        _readStore = readStore;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<ProjectCardDto>> GetProjectsAsync(
        string? search = null,
        ProjectStatus? status = null,
        bool includeArchived = false,
        CancellationToken ct = default)
        => _readStore.GetProjectsAsync(search, status, includeArchived, _timeProvider.GetUtcNow().UtcDateTime, ct);

    public Task<ProjectDetailDto?> GetProjectByIdAsync(Guid projectId, CancellationToken ct = default)
        => _readStore.GetProjectByIdAsync(projectId, ct);

    public async Task<ProjectDetailDto> CreateProjectAsync(CreateProjectRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedKey = (request.Key ?? string.Empty).Trim().ToUpperInvariant();
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        if (!await session.WorkflowExistsAsync(request.WorkflowId, ct))
        {
            throw new NotFoundException(nameof(Workflow), request.WorkflowId);
        }

        var project = new Project(
            request.Name,
            normalizedKey,
            request.WorkflowId,
            request.Description,
            request.Status,
            request.StartDate,
            request.DueDate,
            request.Color,
            utcNow);

        if (await session.ProjectKeyExistsAsync(project.Key, null, ct))
        {
            throw new DomainValidationException($"A project with key '{project.Key}' already exists.");
        }

        session.Add(project);
        await session.SaveChangesAsync(ct);

        return await _readStore.GetProjectByIdAsync(project.Id, ct)
            ?? throw new NotFoundException(nameof(Project), project.Id);
    }

    public async Task<ProjectDetailDto> UpdateProjectAsync(Guid projectId, UpdateProjectRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedKey = (request.Key ?? string.Empty).Trim().ToUpperInvariant();
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var project = await session.GetProjectForUpdateAsync(projectId, ct)
            ?? throw new NotFoundException(nameof(Project), projectId);

        if (request.WorkflowId != project.WorkflowId)
        {
            if (await session.ProjectHasTasksAsync(projectId, ct))
            {
                throw new DomainValidationException("Cannot change a project's workflow while it still has tasks.");
            }

            if (!await session.WorkflowExistsAsync(request.WorkflowId, ct))
            {
                throw new NotFoundException(nameof(Workflow), request.WorkflowId);
            }

            project.WorkflowId = request.WorkflowId;
        }

        if (await session.ProjectKeyExistsAsync(normalizedKey, projectId, ct))
        {
            throw new DomainValidationException($"A project with key '{normalizedKey}' already exists.");
        }

        project.UpdateDetails(
            request.Name,
            normalizedKey,
            request.Description,
            request.Status,
            request.Color,
            utcNow);

        project.UpdateDates(request.StartDate, request.DueDate, utcNow);

        await session.SaveChangesAsync(ct);

        return await _readStore.GetProjectByIdAsync(project.Id, ct)
            ?? throw new NotFoundException(nameof(Project), project.Id);
    }

    public async Task ArchiveProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var project = await session.GetProjectForUpdateAsync(projectId, ct)
            ?? throw new NotFoundException(nameof(Project), projectId);

        project.Archive(_timeProvider.GetUtcNow().UtcDateTime);
        await session.SaveChangesAsync(ct);
    }

    public async Task RestoreProjectAsync(Guid projectId, ProjectStatus status = ProjectStatus.Active, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var project = await session.GetProjectForUpdateAsync(projectId, ct)
            ?? throw new NotFoundException(nameof(Project), projectId);

        project.Restore(status, _timeProvider.GetUtcNow().UtcDateTime);
        await session.SaveChangesAsync(ct);
    }

    public async Task DeleteProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var project = await session.GetProjectForUpdateAsync(projectId, ct)
            ?? throw new NotFoundException(nameof(Project), projectId);

        // Clean up and save TaskDependency rows first inside a transaction so SQLite's
        // cascade delete from Projects -> TaskItems does not hit TaskDependency.DependsOnTaskId Restrict FK.
        await session.ExecuteInTransactionAsync(async token =>
        {
            await session.RemoveProjectTaskDependenciesAsync(projectId, token);
            await session.SaveChangesAsync(token);

            session.Remove(project);
            await session.SaveChangesAsync(token);
        }, ct);
    }

    public Task<ProjectOverviewDto?> GetProjectOverviewAsync(Guid projectId, CancellationToken ct = default)
        => _readStore.GetProjectOverviewAsync(projectId, _timeProvider.GetUtcNow().UtcDateTime, ct);

    public Task<IReadOnlyList<MilestoneDto>> GetMilestonesAsync(Guid projectId, CancellationToken ct = default)
        => _readStore.GetMilestonesAsync(projectId, ct);

    public async Task<MilestoneDto> CreateMilestoneAsync(Guid projectId, SaveMilestoneRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        if (!await session.ProjectExistsAsync(projectId, ct))
        {
            throw new NotFoundException(nameof(Project), projectId);
        }

        var milestone = new Milestone(
            projectId,
            request.Name,
            request.Description,
            request.DueDate,
            request.IsCompleted,
            _timeProvider.GetUtcNow().UtcDateTime);

        session.Add(milestone);
        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetMilestonesAsync(projectId, ct);
        return list.First(m => m.Id == milestone.Id);
    }

    public async Task<MilestoneDto> UpdateMilestoneAsync(Guid milestoneId, SaveMilestoneRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var milestone = await session.GetMilestoneForUpdateAsync(milestoneId, ct)
            ?? throw new NotFoundException(nameof(Milestone), milestoneId);

        milestone.Update(request.Name, request.Description, request.DueDate, request.IsCompleted);
        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetMilestonesAsync(milestone.ProjectId, ct);
        return list.First(m => m.Id == milestone.Id);
    }

    public async Task DeleteMilestoneAsync(Guid milestoneId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var milestone = await session.GetMilestoneForUpdateAsync(milestoneId, ct)
            ?? throw new NotFoundException(nameof(Milestone), milestoneId);

        session.Remove(milestone);
        await session.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<ProjectNoteDto>> GetNotesAsync(Guid projectId, CancellationToken ct = default)
        => _readStore.GetNotesAsync(projectId, ct);

    public async Task<ProjectNoteDto> CreateNoteAsync(Guid projectId, SaveProjectNoteRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        if (!await session.ProjectExistsAsync(projectId, ct))
        {
            throw new NotFoundException(nameof(Project), projectId);
        }

        var note = new ProjectNote(
            projectId,
            request.Title,
            request.Body,
            _timeProvider.GetUtcNow().UtcDateTime);

        session.Add(note);
        await session.SaveChangesAsync(ct);

        return new ProjectNoteDto(note.Id, note.ProjectId, note.Title, note.Body, note.CreatedAt, note.UpdatedAt);
    }

    public async Task<ProjectNoteDto> UpdateNoteAsync(Guid noteId, SaveProjectNoteRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var note = await session.GetProjectNoteForUpdateAsync(noteId, ct)
            ?? throw new NotFoundException(nameof(ProjectNote), noteId);

        note.Update(request.Title, request.Body, _timeProvider.GetUtcNow().UtcDateTime);
        await session.SaveChangesAsync(ct);

        return new ProjectNoteDto(note.Id, note.ProjectId, note.Title, note.Body, note.CreatedAt, note.UpdatedAt);
    }

    public async Task DeleteNoteAsync(Guid noteId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var note = await session.GetProjectNoteForUpdateAsync(noteId, ct)
            ?? throw new NotFoundException(nameof(ProjectNote), noteId);

        session.Remove(note);
        await session.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<RepositoryLinkDto>> GetRepositoryLinksAsync(Guid projectId, CancellationToken ct = default)
        => _readStore.GetRepositoryLinksAsync(projectId, ct);

    public async Task<RepositoryLinkDto> CreateRepositoryLinkAsync(Guid projectId, SaveRepositoryLinkRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        if (!await session.ProjectExistsAsync(projectId, ct))
        {
            throw new NotFoundException(nameof(Project), projectId);
        }

        var link = new RepositoryLink(
            projectId,
            (request.Url ?? string.Empty).Trim(),
            request.Provider,
            request.DefaultBranch,
            request.Notes);

        session.Add(link);
        await session.SaveChangesAsync(ct);

        return new RepositoryLinkDto(link.Id, link.ProjectId, link.Url, link.Provider, link.DefaultBranch, link.Notes);
    }

    public async Task<RepositoryLinkDto> UpdateRepositoryLinkAsync(Guid repoLinkId, SaveRepositoryLinkRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var link = await session.GetRepositoryLinkForUpdateAsync(repoLinkId, ct)
            ?? throw new NotFoundException(nameof(RepositoryLink), repoLinkId);

        link.Update(
            (request.Url ?? string.Empty).Trim(),
            request.Provider,
            request.DefaultBranch,
            request.Notes);

        await session.SaveChangesAsync(ct);

        return new RepositoryLinkDto(link.Id, link.ProjectId, link.Url, link.Provider, link.DefaultBranch, link.Notes);
    }

    public async Task DeleteRepositoryLinkAsync(Guid repoLinkId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var link = await session.GetRepositoryLinkForUpdateAsync(repoLinkId, ct)
            ?? throw new NotFoundException(nameof(RepositoryLink), repoLinkId);

        session.Remove(link);
        await session.SaveChangesAsync(ct);
    }
}
