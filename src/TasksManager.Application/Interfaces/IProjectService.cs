using TasksManager.Application.DTOs;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Interfaces;

public interface IProjectService
{
    Task<IReadOnlyList<ProjectCardDto>> GetProjectsAsync(
        string? search = null,
        ProjectStatus? status = null,
        bool includeArchived = false,
        CancellationToken ct = default);

    Task<ProjectDetailDto?> GetProjectByIdAsync(Guid projectId, CancellationToken ct = default);
    Task<ProjectDetailDto> CreateProjectAsync(CreateProjectRequest request, CancellationToken ct = default);
    Task<ProjectDetailDto> UpdateProjectAsync(Guid projectId, UpdateProjectRequest request, CancellationToken ct = default);
    Task ArchiveProjectAsync(Guid projectId, CancellationToken ct = default);
    Task RestoreProjectAsync(Guid projectId, ProjectStatus status = ProjectStatus.Active, CancellationToken ct = default);
    Task DeleteProjectAsync(Guid projectId, CancellationToken ct = default);

    Task<ProjectOverviewDto?> GetProjectOverviewAsync(Guid projectId, CancellationToken ct = default);

    Task<IReadOnlyList<MilestoneDto>> GetMilestonesAsync(Guid projectId, CancellationToken ct = default);
    Task<MilestoneDto> CreateMilestoneAsync(Guid projectId, SaveMilestoneRequest request, CancellationToken ct = default);
    Task<MilestoneDto> UpdateMilestoneAsync(Guid milestoneId, SaveMilestoneRequest request, CancellationToken ct = default);
    Task DeleteMilestoneAsync(Guid milestoneId, CancellationToken ct = default);

    Task<IReadOnlyList<ProjectNoteDto>> GetNotesAsync(Guid projectId, CancellationToken ct = default);
    Task<ProjectNoteDto> CreateNoteAsync(Guid projectId, SaveProjectNoteRequest request, CancellationToken ct = default);
    Task<ProjectNoteDto> UpdateNoteAsync(Guid noteId, SaveProjectNoteRequest request, CancellationToken ct = default);
    Task DeleteNoteAsync(Guid noteId, CancellationToken ct = default);

    Task<IReadOnlyList<RepositoryLinkDto>> GetRepositoryLinksAsync(Guid projectId, CancellationToken ct = default);
    Task<RepositoryLinkDto> CreateRepositoryLinkAsync(Guid projectId, SaveRepositoryLinkRequest request, CancellationToken ct = default);
    Task<RepositoryLinkDto> UpdateRepositoryLinkAsync(Guid repoLinkId, SaveRepositoryLinkRequest request, CancellationToken ct = default);
    Task DeleteRepositoryLinkAsync(Guid repoLinkId, CancellationToken ct = default);
}
