using TasksManager.Domain.Common;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Entities;

public class Person : BaseEntity, IAuditableEntity
{
    public string FullName { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public string? Title { get; set; }
    public string AvatarColor { get; private set; } = "#22d3ee";
    public decimal CapacityHoursPerWeek { get; private set; } = 40m;
    public bool IsActive { get; set; } = true;
    public string? IdentityUserId { get; set; }
    public DateTime CreatedAt { get; private set; }

    public ICollection<ProjectMember> ProjectMemberships { get; } = new List<ProjectMember>();
    public ICollection<TaskItem> AssignedTasks { get; } = new List<TaskItem>();
    public ICollection<TimeEntry> TimeEntries { get; } = new List<TimeEntry>();
    public ICollection<Comment> Comments { get; } = new List<Comment>();

    private Person()
    {
    }

    public Person(
        string fullName,
        string? email = null,
        string? title = null,
        string avatarColor = "#22d3ee",
        decimal capacityHoursPerWeek = 40m,
        bool isActive = true,
        string? identityUserId = null,
        DateTime? utcNow = null)
    {
        Update(fullName, email, title, avatarColor, capacityHoursPerWeek, isActive);
        IdentityUserId = string.IsNullOrWhiteSpace(identityUserId) ? null : identityUserId.Trim();
        CreatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void Update(
        string fullName,
        string? email,
        string? title,
        string avatarColor,
        decimal capacityHoursPerWeek,
        bool isActive)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new DomainValidationException("Person full name is required.");
        }

        var trimmedName = fullName.Trim();
        if (trimmedName.Length > 120)
        {
            throw new DomainValidationException("Person full name cannot exceed 120 characters.");
        }

        if (capacityHoursPerWeek < 0m)
        {
            throw new DomainValidationException("CapacityHoursPerWeek cannot be negative.");
        }

        FullName = trimmedName;
        Email = NormalizeOptional(email, 200, nameof(Email));
        Title = NormalizeOptional(title, 100, nameof(Title));
        AvatarColor = ColorValidationRules.ValidateHexColor(avatarColor, nameof(AvatarColor));
        CapacityHoursPerWeek = capacityHoursPerWeek;
        IsActive = isActive;
    }

    private static string? NormalizeOptional(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainValidationException($"{fieldName} cannot exceed {maxLength} characters.");
        }

        return trimmed;
    }
}
