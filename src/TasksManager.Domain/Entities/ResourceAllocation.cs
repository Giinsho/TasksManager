using TasksManager.Domain.Common;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Entities;

public class ResourceAllocation : BaseEntity, IAuditableEntity
{
    public Guid ProjectId { get; private set; }
    public Guid ResourceId { get; private set; }
    public decimal AllocatedAmount { get; private set; }
    public DateTime? StartDate { get; private set; }
    public DateTime? EndDate { get; private set; }
    public string? Notes { get; set; }

    public Project Project { get; private set; } = null!;
    public Resource Resource { get; private set; } = null!;

    private ResourceAllocation()
    {
    }

    public ResourceAllocation(
        Guid projectId,
        Guid resourceId,
        decimal allocatedAmount,
        DateTime? startDate = null,
        DateTime? endDate = null,
        string? notes = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainValidationException("ProjectId cannot be empty.");
        }

        if (resourceId == Guid.Empty)
        {
            throw new DomainValidationException("ResourceId cannot be empty.");
        }

        ProjectId = projectId;
        ResourceId = resourceId;
        Update(allocatedAmount, startDate, endDate, notes);
    }

    public void Update(
        decimal allocatedAmount,
        DateTime? startDate,
        DateTime? endDate,
        string? notes)
    {
        if (allocatedAmount <= 0m)
        {
            throw new DomainValidationException("AllocatedAmount must be greater than zero.");
        }

        DateRangeRules.ValidateDateRange(startDate, endDate, "StartDate", "EndDate");

        string? normalizedNotes = null;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            normalizedNotes = notes.Trim();
            if (normalizedNotes.Length > 500)
            {
                throw new DomainValidationException("Allocation notes cannot exceed 500 characters.");
            }
        }

        AllocatedAmount = allocatedAmount;
        StartDate = UtcDateTime.Normalize(startDate);
        EndDate = UtcDateTime.Normalize(endDate);
        Notes = normalizedNotes;
    }
}
