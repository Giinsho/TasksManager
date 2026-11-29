using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;

namespace TasksManager.Domain.Tests;

public class IssueEntryTests
{
    private static readonly DateTime T1 = new(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime T2 = new(2026, 5, 2, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Constructor_OpenAndResolved_SetsResolvedAtAccordingly()
    {
        var projectId = Guid.CreateVersion7();
        var openIssue = new IssueEntry(projectId, IssueSeverity.Warning, "Open issue", status: IssueStatus.Open, utcNow: T1);
        var resolvedIssue = new IssueEntry(projectId, IssueSeverity.Error, "Resolved issue", status: IssueStatus.Resolved, utcNow: T1);

        Assert.Equal(IssueStatus.Open, openIssue.Status);
        Assert.Null(openIssue.ResolvedAt);

        Assert.Equal(IssueStatus.Resolved, resolvedIssue.Status);
        Assert.Equal(T1, resolvedIssue.ResolvedAt);
    }

    [Fact]
    public void Resolve_SetsStatusAndResolvedAt_AndIsIdempotent()
    {
        var issue = new IssueEntry(Guid.CreateVersion7(), IssueSeverity.Error, "Crash on save", utcNow: T1);

        issue.Resolve(T2);
        Assert.Equal(IssueStatus.Resolved, issue.Status);
        Assert.Equal(T2, issue.ResolvedAt);

        issue.Resolve(T2.AddDays(3));
        Assert.Equal(T2, issue.ResolvedAt);
    }

    [Fact]
    public void Reopen_ClearsResolvedAtAndSetsOpen()
    {
        var issue = new IssueEntry(Guid.CreateVersion7(), IssueSeverity.Critical, "Regression", status: IssueStatus.Resolved, utcNow: T1);

        issue.Reopen();

        Assert.Equal(IssueStatus.Open, issue.Status);
        Assert.Null(issue.ResolvedAt);
    }

    [Fact]
    public void ChangeStatus_AcknowledgedFromResolved_ClearsResolvedAt()
    {
        var issue = new IssueEntry(Guid.CreateVersion7(), IssueSeverity.Error, "API 500", status: IssueStatus.Resolved, utcNow: T1);

        issue.ChangeStatus(IssueStatus.Acknowledged, T2);

        Assert.Equal(IssueStatus.Acknowledged, issue.Status);
        Assert.Null(issue.ResolvedAt);
    }

    [Fact]
    public void ChangeStatus_UndefinedEnum_ThrowsDomainValidationException()
    {
        var issue = new IssueEntry(Guid.CreateVersion7(), IssueSeverity.Info, "Note", utcNow: T1);

        Assert.Throws<DomainValidationException>(() => issue.ChangeStatus((IssueStatus)99, T2));
    }

    [Fact]
    public void ConstructorAndUpdateDetails_EmptyTaskId_ThrowsDomainValidationException()
    {
        var projectId = Guid.CreateVersion7();
        Assert.Throws<DomainValidationException>(() =>
            new IssueEntry(projectId, IssueSeverity.Warning, "Bad Task FK", taskId: Guid.Empty, utcNow: T1));

        var issue = new IssueEntry(projectId, IssueSeverity.Warning, "Valid", utcNow: T1);
        Assert.Throws<DomainValidationException>(() =>
            issue.UpdateDetails(IssueSeverity.Warning, "Valid", null, null, Guid.Empty));
    }
}
