using TasksManager.Domain.Common;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Entities;

public class ProjectMember : BaseEntity, IAuditableEntity
{
    public Guid ProjectId { get; private set; }
    public Guid PersonId { get; private set; }
    public Guid RoleId { get; private set; }
    public DateTime JoinedAt { get; private set; }
    public DateTime? LeftAt { get; private set; }
    public int AllocationPercent { get; private set; }

    public bool IsActive => CheckIsActive(DateTime.UtcNow);

    public Project Project { get; private set; } = null!;
    public Person Person { get; private set; } = null!;
    public Role Role { get; private set; } = null!;

    private ProjectMember()
    {
    }

    public ProjectMember(
        Guid projectId,
        Guid personId,
        Guid roleId,
        DateTime joinedAt,
        int allocationPercent = 100,
        DateTime? leftAt = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainValidationException("ProjectId cannot be empty.");
        }

        if (personId == Guid.Empty)
        {
            throw new DomainValidationException("PersonId cannot be empty.");
        }

        ProjectId = projectId;
        PersonId = personId;
        UpdateRole(roleId);
        UpdateAllocation(allocationPercent);
        UpdateDates(joinedAt, leftAt);
    }

    public static ProjectMember Join(
        Guid projectId,
        Guid personId,
        Guid roleId,
        DateTime joinedAt,
        int allocationPercent = 100,
        DateTime? leftAt = null) =>
        new(projectId, personId, roleId, joinedAt, allocationPercent, leftAt);

    public bool CheckIsActive(DateTime utcNow) =>
        !LeftAt.HasValue || LeftAt.Value > UtcDateTime.Normalize(utcNow);

    public void UpdateDates(DateTime joinedAt, DateTime? leftAt)
    {
        DateRangeRules.ValidateMembershipDates(joinedAt, leftAt);
        JoinedAt = UtcDateTime.Normalize(joinedAt);
        LeftAt = UtcDateTime.Normalize(leftAt);
    }

    public void Leave(DateTime leftAt)
    {
        DateRangeRules.ValidateMembershipDates(JoinedAt, leftAt);
        LeftAt = UtcDateTime.Normalize(leftAt);
    }

    public void UpdateAllocation(int allocationPercent)
    {
        if (allocationPercent is < 0 or > 100)
        {
            throw new DomainValidationException("AllocationPercent must be between 0 and 100.");
        }

        AllocationPercent = allocationPercent;
    }

    public void UpdateRole(Guid roleId)
    {
        if (roleId == Guid.Empty)
        {
            throw new DomainValidationException("RoleId cannot be empty.");
        }

        RoleId = roleId;
    }
}
