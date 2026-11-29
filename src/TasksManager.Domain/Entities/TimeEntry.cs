using TasksManager.Domain.Common;

namespace TasksManager.Domain.Entities;

public class TimeEntry : BaseEntity, IAuditableEntity
{
    public Guid TaskId { get; private set; }
    public Guid? PersonId { get; set; }
    public decimal Hours { get; private set; }
    public DateTime LoggedDate { get; private set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; private set; }

    public TaskItem Task { get; private set; } = null!;
    public Person? Person { get; private set; }

    private TimeEntry()
    {
    }

    public TimeEntry(
        Guid taskId,
        decimal hours,
        DateTime loggedDate,
        Guid? personId = null,
        string? description = null,
        DateTime? utcNow = null)
    {
        if (taskId == Guid.Empty)
        {
            throw new DomainValidationException("TaskId cannot be empty.");
        }

        TaskId = taskId;
        Update(hours, loggedDate, personId, description);
        CreatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void Update(decimal hours, DateTime loggedDate, Guid? personId, string? description)
    {
        if (personId.HasValue && personId.Value == Guid.Empty)
        {
            throw new DomainValidationException("PersonId cannot be empty.");
        }

        if (hours <= 0m)
        {
            throw new DomainValidationException("Logged hours must be greater than zero.");
        }

        string? normalizedDescription = null;
        if (!string.IsNullOrWhiteSpace(description))
        {
            normalizedDescription = description.Trim();
            if (normalizedDescription.Length > 500)
            {
                throw new DomainValidationException("Time entry description cannot exceed 500 characters.");
            }
        }

        Hours = hours;
        LoggedDate = UtcDateTime.NormalizeDate(loggedDate);
        PersonId = personId;
        Description = normalizedDescription;
    }
}
