using TasksManager.Domain.Common;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Entities;

public class Role : BaseEntity, IAuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string Color { get; private set; } = "#8b5cf6";
    public string? Description { get; set; }

    public ICollection<ProjectMember> ProjectMembers { get; } = new List<ProjectMember>();

    private Role()
    {
    }

    public Role(string name, string color = "#8b5cf6", string? description = null)
    {
        Update(name, color, description);
    }

    public void Update(string name, string color, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Role name is required.");
        }

        var trimmedName = name.Trim();
        if (trimmedName.Length > 80)
        {
            throw new DomainValidationException("Role name cannot exceed 80 characters.");
        }

        string? normalizedDescription = null;
        if (!string.IsNullOrWhiteSpace(description))
        {
            normalizedDescription = description.Trim();
            if (normalizedDescription.Length > 500)
            {
                throw new DomainValidationException("Role description cannot exceed 500 characters.");
            }
        }

        Name = trimmedName;
        Color = ColorValidationRules.ValidateHexColor(color, nameof(Color));
        Description = normalizedDescription;
    }
}
