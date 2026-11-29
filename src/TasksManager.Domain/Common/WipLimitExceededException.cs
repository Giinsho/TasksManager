namespace TasksManager.Domain.Common;

public sealed class WipLimitExceededException : DomainException
{
    public Guid StageId { get; }
    public string StageName { get; }
    public int WipLimit { get; }
    public int CurrentCount { get; }

    public WipLimitExceededException(
        string message,
        Guid stageId = default,
        string stageName = "",
        int wipLimit = 0,
        int currentCount = 0) : base(message)
    {
        StageId = stageId;
        StageName = stageName;
        WipLimit = wipLimit;
        CurrentCount = currentCount;
    }

    public WipLimitExceededException(
        Guid stageId,
        string stageName,
        int wipLimit,
        int currentCount,
        string? message = null)
        : base(message ?? $"Stage '{(string.IsNullOrWhiteSpace(stageName) ? stageId.ToString() : stageName)}' has reached its WIP limit of {wipLimit} (current count: {currentCount}).")
    {
        StageId = stageId;
        StageName = stageName;
        WipLimit = wipLimit;
        CurrentCount = currentCount;
    }
}
