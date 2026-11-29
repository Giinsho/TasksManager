using TasksManager.Domain.Enums;

namespace TasksManager.Application.DTOs;

public sealed record TestCaseDto(
    Guid Id,
    Guid ProjectId,
    Guid? TaskId,
    string? TaskTitle,
    string Name,
    string Target,
    TestCaseStatus Status,
    string? Notes,
    DateTime UpdatedAt);

public sealed record SaveTestCaseRequest(
    string Name,
    string Target,
    TestCaseStatus Status = TestCaseStatus.ToWrite,
    Guid? TaskId = null,
    string? Notes = null);

public sealed record IssueFilterRequest(
    Guid? ProjectId = null,
    IssueSeverity? Severity = null,
    IssueStatus? Status = null,
    string? Search = null,
    bool IncludeArchivedProjects = false);

public sealed record IssueEntryDto(
    Guid Id,
    Guid ProjectId,
    string ProjectKey,
    string ProjectName,
    string ProjectColor,
    Guid? TaskId,
    string? TaskTitle,
    IssueSeverity Severity,
    string Title,
    string? Details,
    string? Source,
    IssueStatus Status,
    DateTime CreatedAt,
    DateTime? ResolvedAt);

public sealed record SaveIssueEntryRequest(
    IssueSeverity Severity,
    string Title,
    string? Details = null,
    string? Source = null,
    Guid? TaskId = null,
    IssueStatus Status = IssueStatus.Open);
