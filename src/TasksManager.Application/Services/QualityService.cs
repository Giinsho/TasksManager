using TasksManager.Application.Common;
using TasksManager.Application.DTOs;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Services;

public sealed class QualityService : IQualityService
{
    private readonly IAppSessionFactory _sessionFactory;
    private readonly IAppReadStore _readStore;
    private readonly TimeProvider _timeProvider;

    public QualityService(
        IAppSessionFactory sessionFactory,
        IAppReadStore readStore,
        TimeProvider timeProvider)
    {
        _sessionFactory = sessionFactory;
        _readStore = readStore;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<TestCaseDto>> GetTestCasesAsync(Guid projectId, TestCaseStatus? status = null, CancellationToken ct = default)
        => _readStore.GetTestCasesAsync(projectId, status, ct);

    public async Task<TestCaseDto> CreateTestCaseAsync(Guid projectId, SaveTestCaseRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        if (!await session.ProjectExistsAsync(projectId, ct))
        {
            throw new NotFoundException(nameof(Project), projectId);
        }

        if (request.TaskId.HasValue)
        {
            if (request.TaskId.Value == Guid.Empty)
            {
                throw new DomainValidationException("TaskId cannot be empty.");
            }

            if (!await session.TaskBelongsToProjectAsync(request.TaskId.Value, projectId, ct))
            {
                throw new DomainValidationException("Linked task must belong to the same project as the test case.");
            }
        }

        var testCase = new TestCase(
            projectId,
            request.Name,
            request.Target,
            request.Status,
            request.TaskId,
            request.Notes,
            utcNow);

        session.Add(testCase);
        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetTestCasesAsync(projectId, null, ct);
        return list.First(t => t.Id == testCase.Id);
    }

    public async Task<TestCaseDto> UpdateTestCaseAsync(Guid testCaseId, SaveTestCaseRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var testCase = await session.GetTestCaseForUpdateAsync(testCaseId, ct)
            ?? throw new NotFoundException(nameof(TestCase), testCaseId);

        if (request.TaskId.HasValue)
        {
            if (request.TaskId.Value == Guid.Empty)
            {
                throw new DomainValidationException("TaskId cannot be empty.");
            }

            if (!await session.TaskBelongsToProjectAsync(request.TaskId.Value, testCase.ProjectId, ct))
            {
                throw new DomainValidationException("Linked task must belong to the same project as the test case.");
            }
        }

        testCase.Update(request.Name, request.Target, request.Status, request.TaskId, request.Notes, utcNow);
        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetTestCasesAsync(testCase.ProjectId, null, ct);
        return list.First(t => t.Id == testCase.Id);
    }

    public async Task<TestCaseDto> UpdateTestCaseStatusAsync(Guid testCaseId, TestCaseStatus status, CancellationToken ct = default)
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var testCase = await session.GetTestCaseForUpdateAsync(testCaseId, ct)
            ?? throw new NotFoundException(nameof(TestCase), testCaseId);

        testCase.Update(testCase.Name, testCase.Target, status, testCase.TaskId, testCase.Notes, utcNow);
        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetTestCasesAsync(testCase.ProjectId, null, ct);
        return list.First(t => t.Id == testCase.Id);
    }

    public async Task DeleteTestCaseAsync(Guid testCaseId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var testCase = await session.GetTestCaseForUpdateAsync(testCaseId, ct)
            ?? throw new NotFoundException(nameof(TestCase), testCaseId);

        session.Remove(testCase);
        await session.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<IssueEntryDto>> GetIssuesAsync(IssueFilterRequest? filter = null, CancellationToken ct = default)
        => _readStore.GetIssuesAsync(filter ?? new IssueFilterRequest(), ct);

    public async Task<IssueEntryDto> CreateIssueAsync(Guid projectId, SaveIssueEntryRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        if (!await session.ProjectExistsAsync(projectId, ct))
        {
            throw new NotFoundException(nameof(Project), projectId);
        }

        if (request.TaskId.HasValue)
        {
            if (request.TaskId.Value == Guid.Empty)
            {
                throw new DomainValidationException("TaskId cannot be empty.");
            }

            if (!await session.TaskBelongsToProjectAsync(request.TaskId.Value, projectId, ct))
            {
                throw new DomainValidationException("Linked task must belong to the same project as the issue.");
            }
        }

        var issue = new IssueEntry(
            projectId,
            request.Severity,
            request.Title,
            request.Details,
            request.Source,
            request.TaskId,
            request.Status,
            utcNow);

        session.Add(issue);
        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetIssuesAsync(new IssueFilterRequest(ProjectId: projectId, IncludeArchivedProjects: true), ct);
        return list.First(i => i.Id == issue.Id);
    }

    public async Task<IssueEntryDto> UpdateIssueAsync(Guid issueId, SaveIssueEntryRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var issue = await session.GetIssueEntryForUpdateAsync(issueId, ct)
            ?? throw new NotFoundException(nameof(IssueEntry), issueId);

        if (request.TaskId.HasValue)
        {
            if (request.TaskId.Value == Guid.Empty)
            {
                throw new DomainValidationException("TaskId cannot be empty.");
            }

            if (!await session.TaskBelongsToProjectAsync(request.TaskId.Value, issue.ProjectId, ct))
            {
                throw new DomainValidationException("Linked task must belong to the same project as the issue.");
            }
        }

        issue.UpdateDetails(request.Severity, request.Title, request.Details, request.Source, request.TaskId);
        if (request.Status != issue.Status)
        {
            issue.ChangeStatus(request.Status, utcNow);
        }

        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetIssuesAsync(new IssueFilterRequest(ProjectId: issue.ProjectId, IncludeArchivedProjects: true), ct);
        return list.First(i => i.Id == issue.Id);
    }

    public async Task<IssueEntryDto> ChangeIssueStatusAsync(Guid issueId, IssueStatus newStatus, CancellationToken ct = default)
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        await using var session = await _sessionFactory.CreateSessionAsync(ct);

        var issue = await session.GetIssueEntryForUpdateAsync(issueId, ct)
            ?? throw new NotFoundException(nameof(IssueEntry), issueId);

        issue.ChangeStatus(newStatus, utcNow);
        await session.SaveChangesAsync(ct);

        var list = await _readStore.GetIssuesAsync(new IssueFilterRequest(ProjectId: issue.ProjectId, IncludeArchivedProjects: true), ct);
        return list.First(i => i.Id == issue.Id);
    }

    public async Task DeleteIssueAsync(Guid issueId, CancellationToken ct = default)
    {
        await using var session = await _sessionFactory.CreateSessionAsync(ct);
        var issue = await session.GetIssueEntryForUpdateAsync(issueId, ct)
            ?? throw new NotFoundException(nameof(IssueEntry), issueId);

        session.Remove(issue);
        await session.SaveChangesAsync(ct);
    }
}
