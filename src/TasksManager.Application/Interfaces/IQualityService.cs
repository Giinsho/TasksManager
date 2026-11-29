using TasksManager.Application.DTOs;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Interfaces;

public interface IQualityService
{
    Task<IReadOnlyList<TestCaseDto>> GetTestCasesAsync(Guid projectId, TestCaseStatus? status = null, CancellationToken ct = default);
    Task<TestCaseDto> CreateTestCaseAsync(Guid projectId, SaveTestCaseRequest request, CancellationToken ct = default);
    Task<TestCaseDto> UpdateTestCaseAsync(Guid testCaseId, SaveTestCaseRequest request, CancellationToken ct = default);
    Task<TestCaseDto> UpdateTestCaseStatusAsync(Guid testCaseId, TestCaseStatus status, CancellationToken ct = default);
    Task DeleteTestCaseAsync(Guid testCaseId, CancellationToken ct = default);

    Task<IReadOnlyList<IssueEntryDto>> GetIssuesAsync(IssueFilterRequest? filter = null, CancellationToken ct = default);
    Task<IssueEntryDto> CreateIssueAsync(Guid projectId, SaveIssueEntryRequest request, CancellationToken ct = default);
    Task<IssueEntryDto> UpdateIssueAsync(Guid issueId, SaveIssueEntryRequest request, CancellationToken ct = default);
    Task<IssueEntryDto> ChangeIssueStatusAsync(Guid issueId, IssueStatus newStatus, CancellationToken ct = default);
    Task DeleteIssueAsync(Guid issueId, CancellationToken ct = default);
}
