using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;

namespace TasksManager.Domain.Tests;

public class ProjectMemberTests
{
    private static readonly DateTime JoinedAt = new(2026, 5, 1, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Join_ValidInputs_InitializesUtcDatesAndActive()
    {
        var member = ProjectMember.Join(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            JoinedAt,
            allocationPercent: 80);

        Assert.Equal(7, member.Id.Version);
        Assert.Equal(JoinedAt, member.JoinedAt);
        Assert.Equal(DateTimeKind.Utc, member.JoinedAt.Kind);
        Assert.Null(member.LeftAt);
        Assert.Equal(80, member.AllocationPercent);
        Assert.True(member.IsActive);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Join_InvalidAllocationPercent_ThrowsDomainValidationException(int percent)
    {
        Assert.Throws<DomainValidationException>(() =>
            ProjectMember.Join(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                JoinedAt,
                allocationPercent: percent));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void Join_BoundaryAllocationPercent_Succeeds(int percent)
    {
        var member = ProjectMember.Join(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            JoinedAt,
            allocationPercent: percent);

        Assert.Equal(percent, member.AllocationPercent);
    }

    [Fact]
    public void Leave_BeforeJoinedAt_ThrowsDomainValidationException()
    {
        var member = ProjectMember.Join(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            JoinedAt);

        Assert.Throws<DomainValidationException>(() => member.Leave(JoinedAt.AddSeconds(-1)));
    }

    [Fact]
    public void Leave_EqualToJoinedAt_Succeeds()
    {
        var member = ProjectMember.Join(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            JoinedAt);

        member.Leave(JoinedAt);

        Assert.Equal(JoinedAt, member.LeftAt);
    }

    public static TheoryData<DateTime?, DateTime, bool> ActiveBoundaryCases => new()
    {
        { null, new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc), true },
        { new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc), true },
        { new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc), false },
        { new DateTime(2026, 5, 5, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc), false }
    };

    [Theory]
    [MemberData(nameof(ActiveBoundaryCases))]
    public void CheckIsActive_BoundaryChecks(DateTime? leftAt, DateTime utcNow, bool expectedActive)
    {
        var member = ProjectMember.Join(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            JoinedAt,
            leftAt: leftAt);

        Assert.Equal(expectedActive, member.CheckIsActive(utcNow));
    }

    [Fact]
    public void UpdateDates_LeftBeforeJoined_ThrowsDomainValidationException()
    {
        var member = ProjectMember.Join(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            JoinedAt);

        Assert.Throws<DomainValidationException>(() =>
            member.UpdateDates(JoinedAt.AddDays(5), JoinedAt.AddDays(4)));
    }

    [Fact]
    public void UpdateRoleAndAllocation_ValidValues_UpdatesProperties()
    {
        var member = ProjectMember.Join(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            JoinedAt);
        var newRoleId = Guid.CreateVersion7();

        member.UpdateRole(newRoleId);
        member.UpdateAllocation(50);

        Assert.Equal(newRoleId, member.RoleId);
        Assert.Equal(50, member.AllocationPercent);
        Assert.Throws<DomainValidationException>(() => member.UpdateRole(Guid.Empty));
    }
}
