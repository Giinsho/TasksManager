using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Tests;

public class ProjectAndMetadataValidationTests
{
    [Theory]
    [InlineData("AB")]
    [InlineData("TM123")]
    [InlineData("A123456789012345")]
    public void ProjectKey_ValidKeys_Succeed(string validKey)
    {
        Assert.True(ProjectKeyRules.IsValidProjectKey(validKey));

        var project = new Project("Demo Project", validKey, Guid.CreateVersion7());
        Assert.Equal(validKey, project.Key);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("12345678901234567")]
    [InlineData("ab")]
    [InlineData("tm")]
    [InlineData("AB-1")]
    [InlineData("AB 1")]
    [InlineData("")]
    [InlineData(null)]
    public void ProjectKey_InvalidKeys_ThrowDomainValidationException(string? invalidKey)
    {
        Assert.False(ProjectKeyRules.IsValidProjectKey(invalidKey));
        Assert.Throws<DomainValidationException>(() =>
            new Project("Demo Project", invalidKey!, Guid.CreateVersion7()));
    }

    [Theory]
    [InlineData("http://localhost:3000/org/repo")]
    [InlineData("https://github.com/org/TasksManager")]
    [InlineData("ssh://git@github.com/org/TasksManager.git")]
    public void RepositoryLink_ValidUrls_Succeed(string validUrl)
    {
        Assert.True(RepositoryUrlRules.IsValidRepositoryUrl(validUrl));

        var link = new RepositoryLink(Guid.CreateVersion7(), validUrl);
        Assert.Equal(validUrl, link.Url);
    }

    [Theory]
    [InlineData("ftp://example.com/repo")]
    [InlineData("file:///c:/repo")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/org/repo")]
    [InlineData("https:///path")]
    [InlineData("git@github.com:org/repo.git")]
    [InlineData(" https://github.com/org/repo")]
    [InlineData("")]
    [InlineData(null)]
    public void RepositoryLink_InvalidUrls_ThrowDomainValidationException(string? invalidUrl)
    {
        Assert.False(RepositoryUrlRules.IsValidRepositoryUrl(invalidUrl));
        Assert.Throws<DomainValidationException>(() =>
            new RepositoryLink(Guid.CreateVersion7(), invalidUrl!));
    }

    [Fact]
    public void RepositoryLink_UrlOver500Characters_ThrowsDomainValidationException()
    {
        var overLengthUrl = "https://github.com/org/" + new string('a', 490);
        Assert.True(overLengthUrl.Length > 500);

        Assert.Throws<DomainValidationException>(() =>
            new RepositoryLink(Guid.CreateVersion7(), overLengthUrl));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TimeEntry_ZeroOrNegativeHours_ThrowsDomainValidationException(decimal badHours)
    {
        Assert.Throws<DomainValidationException>(() =>
            new TimeEntry(Guid.CreateVersion7(), badHours, DateTime.UtcNow));
    }

    [Fact]
    public void TimeEntry_PositiveHours_Succeeds()
    {
        var entry = new TimeEntry(Guid.CreateVersion7(), 0.25m, new DateTime(2026, 5, 1));

        Assert.Equal(0.25m, entry.Hours);
        Assert.Equal(DateTimeKind.Utc, entry.LoggedDate.Kind);
    }

    [Fact]
    public void ResourceAllocation_ZeroAmountOrInvalidDates_ThrowsDomainValidationException()
    {
        var projectId = Guid.CreateVersion7();
        var resourceId = Guid.CreateVersion7();
        var start = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);
        var endBefore = new DateTime(2026, 5, 5, 0, 0, 0, DateTimeKind.Utc);

        Assert.Throws<DomainValidationException>(() =>
            new ResourceAllocation(projectId, resourceId, 0m));

        Assert.Throws<DomainValidationException>(() =>
            new ResourceAllocation(projectId, resourceId, 5m, start, endBefore));
    }

    [Fact]
    public void BaseEntity_Id_UsesGuidVersion7()
    {
        var project = new Project("Tasks", "TM", Guid.CreateVersion7());
        var workflow = new Workflow("Kanban");
        var changeLog = new ChangeLog("Project", project.Id.ToString(), AuditAction.Created, "{}");

        Assert.Equal(7, project.Id.Version);
        Assert.Equal(7, workflow.Id.Version);
        Assert.Equal(7, changeLog.Id.Version);
        Assert.IsAssignableFrom<IAuditableEntity>(project);
        Assert.IsAssignableFrom<IAuditableEntity>(workflow);
        Assert.IsNotAssignableFrom<IAuditableEntity>(changeLog);
    }

    [Fact]
    public void Project_ArchiveAndRestore_EnforcesStatusRules()
    {
        var t1 = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var t2 = t1.AddDays(1);
        var project = new Project("Core", "CORE", Guid.CreateVersion7(), utcNow: t1);

        project.Archive(t2);
        Assert.Equal(ProjectStatus.Archived, project.Status);
        Assert.Equal(t2, project.UpdatedAt);

        Assert.Throws<DomainValidationException>(() => project.Restore(ProjectStatus.Archived, t2));

        project.Restore(ProjectStatus.Active, t2.AddHours(1));
        Assert.Equal(ProjectStatus.Active, project.Status);
    }

    [Fact]
    public void OptionalForeignKeys_GuidEmpty_ThrowsDomainValidationException()
    {
        Assert.Throws<DomainValidationException>(() =>
            new TestCase(Guid.CreateVersion7(), "TC", "Target", taskId: Guid.Empty));

        Assert.Throws<DomainValidationException>(() =>
            new TimeEntry(Guid.CreateVersion7(), 1m, DateTime.UtcNow, personId: Guid.Empty));

        Assert.Throws<DomainValidationException>(() =>
            new Comment(Guid.CreateVersion7(), "Hello", authorId: Guid.Empty));
    }
}
