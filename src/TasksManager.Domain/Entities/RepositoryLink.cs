using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Entities;

public class RepositoryLink : BaseEntity, IAuditableEntity
{
    public Guid ProjectId { get; private set; }
    public string Url { get; private set; } = string.Empty;
    public RepositoryProvider Provider { get; set; } = RepositoryProvider.GitHub;
    public string DefaultBranch { get; private set; } = "main";
    public string? Notes { get; set; }

    public Project Project { get; private set; } = null!;

    private RepositoryLink()
    {
    }

    public RepositoryLink(
        Guid projectId,
        string url,
        RepositoryProvider provider = RepositoryProvider.GitHub,
        string defaultBranch = "main",
        string? notes = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainValidationException("ProjectId cannot be empty.");
        }

        ProjectId = projectId;
        Update(url, provider, defaultBranch, notes);
    }

    public void Update(
        string url,
        RepositoryProvider provider,
        string defaultBranch,
        string? notes)
    {
        if (!Enum.IsDefined(provider))
        {
            throw new DomainValidationException($"Invalid RepositoryProvider value '{(int)provider}'.");
        }

        if (string.IsNullOrWhiteSpace(defaultBranch))
        {
            throw new DomainValidationException("DefaultBranch is required.");
        }

        var trimmedBranch = defaultBranch.Trim();
        if (trimmedBranch.Length > 100)
        {
            throw new DomainValidationException("DefaultBranch cannot exceed 100 characters.");
        }

        string? normalizedNotes = null;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            normalizedNotes = notes.Trim();
            if (normalizedNotes.Length > 2000)
            {
                throw new DomainValidationException("Repository notes cannot exceed 2000 characters.");
            }
        }

        Url = RepositoryUrlRules.Validate(url);
        Provider = provider;
        DefaultBranch = trimmedBranch;
        Notes = normalizedNotes;
    }
}
