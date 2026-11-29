using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Entities;

public class TaskItem : BaseEntity, IAuditableEntity
{
    public Guid ProjectId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; set; }
    public Guid StageId { get; private set; }
    private Guid? _workflowId;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public Guid? AssigneeId { get; set; }
    public decimal? EstimateHours { get; private set; }
    public DateTime? StartDate { get; private set; }
    public DateTime? DueDate { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public Guid? ParentTaskId { get; private set; }
    public Guid? MilestoneId { get; set; }
    public string? Tags { get; set; }
    public int Order { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public TimeSpan? Duration => StartDate.HasValue && DueDate.HasValue
        ? DueDate.Value - StartDate.Value
        : null;

    public bool IsOverdue => CheckIsOverdue(DateTime.UtcNow);

    public decimal LoggedHours => TimeEntries.Sum(e => e.Hours);

    public Project Project { get; private set; } = null!;
    public WorkflowStage Stage { get; private set; } = null!;
    public Person? Assignee { get; private set; }
    public TaskItem? ParentTask { get; private set; }
    public Milestone? Milestone { get; private set; }
    public ICollection<TaskItem> Subtasks { get; } = new List<TaskItem>();
    public ICollection<TaskDependency> Dependencies { get; } = new List<TaskDependency>();
    public ICollection<TaskDependency> Dependents { get; } = new List<TaskDependency>();
    public ICollection<TimeEntry> TimeEntries { get; } = new List<TimeEntry>();
    public ICollection<Comment> Comments { get; } = new List<Comment>();
    public ICollection<TestCase> TestCases { get; } = new List<TestCase>();
    public ICollection<IssueEntry> IssueEntries { get; } = new List<IssueEntry>();

    private TaskItem()
    {
    }

    public TaskItem(
        Guid projectId,
        string title,
        DateTime? utcNow = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainValidationException("ProjectId cannot be empty.");
        }

        ProjectId = projectId;
        Title = ValidateTitle(title);

        var now = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
        CreatedAt = now;
        UpdatedAt = now;
    }

    public TaskItem(
        Guid projectId,
        string title,
        WorkflowStage initialStage,
        int targetStageProjectTaskCount = 0,
        TaskPriority priority = TaskPriority.Medium,
        string? description = null,
        Guid? assigneeId = null,
        decimal? estimateHours = null,
        DateTime? startDate = null,
        DateTime? dueDate = null,
        Guid? parentTaskId = null,
        Guid? milestoneId = null,
        string? tags = null,
        int order = 0,
        DateTime? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(initialStage);

        if (projectId == Guid.Empty)
        {
            throw new DomainValidationException("ProjectId cannot be empty.");
        }

        if (!Enum.IsDefined(priority))
        {
            throw new DomainValidationException($"Invalid TaskPriority value '{(int)priority}'.");
        }

        if (estimateHours.HasValue && estimateHours.Value < 0m)
        {
            throw new DomainValidationException("EstimateHours cannot be negative.");
        }

        if (order < 0)
        {
            throw new DomainValidationException("Task order cannot be negative.");
        }

        if (assigneeId.HasValue && assigneeId.Value == Guid.Empty)
        {
            throw new DomainValidationException("AssigneeId cannot be empty.");
        }

        if (milestoneId.HasValue && milestoneId.Value == Guid.Empty)
        {
            throw new DomainValidationException("MilestoneId cannot be empty.");
        }

        if (parentTaskId.HasValue && parentTaskId.Value == Guid.Empty)
        {
            throw new DomainValidationException("ParentTaskId cannot be empty.");
        }

        if (parentTaskId.HasValue && parentTaskId.Value == Id)
        {
            throw new DependencyCycleException("A task cannot be its own parent.", Id, parentTaskId.Value);
        }

        DateRangeRules.ValidateDateRange(startDate, dueDate);

        var now = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);

        ProjectId = projectId;
        Title = ValidateTitle(title);
        Description = NormalizeOptional(description, 8000, nameof(Description));
        Priority = priority;
        AssigneeId = assigneeId;
        EstimateHours = estimateHours;
        StartDate = UtcDateTime.Normalize(startDate);
        DueDate = UtcDateTime.Normalize(dueDate);
        ParentTaskId = parentTaskId;
        MilestoneId = milestoneId;
        Tags = NormalizeOptional(tags, 500, nameof(Tags));
        Order = order;
        CreatedAt = now;
        UpdatedAt = now;

        SetInitialStage(initialStage, targetStageProjectTaskCount, now);
    }

    public bool CheckIsOverdue(DateTime utcNow)
    {
        if (!DueDate.HasValue || CompletedAt.HasValue || Stage?.Category == StageCategory.Done)
        {
            return false;
        }

        var normalizedDue = UtcDateTime.Normalize(DueDate.Value).Date;
        var normalizedNow = UtcDateTime.Normalize(utcNow).Date;
        return normalizedDue < normalizedNow;
    }

    public void SetInitialStage(WorkflowStage initialStage, int targetStageProjectTaskCount, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(initialStage);

        if (targetStageProjectTaskCount < 0)
        {
            throw new DomainValidationException("Target stage task count cannot be negative.");
        }

        if (StageId != Guid.Empty)
        {
            throw new DomainValidationException("Initial stage has already been set; use MoveToStage instead.");
        }

        if (initialStage.WipLimit.HasValue && targetStageProjectTaskCount >= initialStage.WipLimit.Value)
        {
            throw new WipLimitExceededException(
                initialStage.Id,
                initialStage.Name,
                initialStage.WipLimit.Value,
                targetStageProjectTaskCount);
        }

        var normalizedNow = UtcDateTime.Normalize(utcNow);
        StageId = initialStage.Id;
        _workflowId = initialStage.WorkflowId;
        CompletedAt = initialStage.Category == StageCategory.Done ? normalizedNow : null;
        UpdatedAt = normalizedNow;
    }

    public void MoveToStage(
        WorkflowStage currentStage,
        WorkflowStage targetStage,
        int targetStageProjectTaskCount,
        IReadOnlyCollection<WorkflowTransition> workflowTransitions,
        DateTime? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(currentStage);
        ArgumentNullException.ThrowIfNull(targetStage);
        ArgumentNullException.ThrowIfNull(workflowTransitions);

        if (targetStageProjectTaskCount < 0)
        {
            throw new DomainValidationException("Target stage task count cannot be negative.");
        }

        if (StageId == Guid.Empty)
        {
            throw new WorkflowTransitionException(
                "Task has no initial stage set.",
                targetStage.WorkflowId,
                null,
                targetStage.Id);
        }

        if (currentStage.Id != StageId)
        {
            throw new WorkflowTransitionException(
                "Current stage does not match the task's current StageId.",
                currentStage.WorkflowId,
                StageId,
                targetStage.Id);
        }

        if (currentStage.WorkflowId != targetStage.WorkflowId)
        {
            throw new WorkflowTransitionException(
                "Cannot move task to a stage belonging to a different workflow.",
                targetStage.WorkflowId,
                StageId,
                targetStage.Id);
        }

        _workflowId ??= currentStage.WorkflowId;
        MoveToStage(targetStage, targetStageProjectTaskCount, workflowTransitions, utcNow);
    }

    public void MoveToStage(
        WorkflowStage targetStage,
        int targetStageProjectTaskCount,
        IReadOnlyCollection<WorkflowTransition> workflowTransitions,
        DateTime? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(targetStage);
        ArgumentNullException.ThrowIfNull(workflowTransitions);

        if (targetStageProjectTaskCount < 0)
        {
            throw new DomainValidationException("Target stage task count cannot be negative.");
        }

        if (StageId == Guid.Empty)
        {
            throw new WorkflowTransitionException(
                "Task has no initial stage set.",
                targetStage.WorkflowId,
                null,
                targetStage.Id);
        }

        var knownWorkflowId = Stage?.WorkflowId ?? _workflowId;
        if (knownWorkflowId.HasValue && knownWorkflowId.Value != targetStage.WorkflowId)
        {
            throw new WorkflowTransitionException(
                "Cannot move task to a stage belonging to a different workflow.",
                targetStage.WorkflowId,
                StageId,
                targetStage.Id);
        }

        var normalizedNow = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);

        if (StageId == targetStage.Id)
        {
            if (targetStage.Category == StageCategory.Done)
            {
                CompletedAt ??= normalizedNow;
            }
            else
            {
                CompletedAt = null;
            }

            _workflowId = targetStage.WorkflowId;
            UpdatedAt = normalizedNow;
            return;
        }

        var allowed = workflowTransitions.Any(t =>
            t.WorkflowId == targetStage.WorkflowId
            && t.FromStageId == StageId
            && t.ToStageId == targetStage.Id);

        if (!allowed)
        {
            throw new WorkflowTransitionException(
                $"Transition from '{Stage?.Name ?? StageId.ToString()}' to '{targetStage.Name}' is not allowed.",
                targetStage.WorkflowId,
                StageId,
                targetStage.Id);
        }

        if (targetStage.WipLimit.HasValue && targetStageProjectTaskCount >= targetStage.WipLimit.Value)
        {
            throw new WipLimitExceededException(
                targetStage.Id,
                targetStage.Name,
                targetStage.WipLimit.Value,
                targetStageProjectTaskCount);
        }

        if (targetStage.Category == StageCategory.Done)
        {
            CompletedAt ??= normalizedNow;
        }
        else
        {
            CompletedAt = null;
        }

        StageId = targetStage.Id;
        Stage = null!;
        _workflowId = targetStage.WorkflowId;
        UpdatedAt = normalizedNow;
    }

    public void UpdateDetails(
        string title,
        string? description,
        TaskPriority priority,
        Guid? assigneeId,
        decimal? estimateHours,
        DateTime? startDate,
        DateTime? dueDate,
        Guid? milestoneId,
        string? tags,
        DateTime? utcNow = null)
    {
        if (!Enum.IsDefined(priority))
        {
            throw new DomainValidationException($"Invalid TaskPriority value '{(int)priority}'.");
        }

        if (estimateHours.HasValue && estimateHours.Value < 0m)
        {
            throw new DomainValidationException("EstimateHours cannot be negative.");
        }

        if (assigneeId.HasValue && assigneeId.Value == Guid.Empty)
        {
            throw new DomainValidationException("AssigneeId cannot be empty.");
        }

        if (milestoneId.HasValue && milestoneId.Value == Guid.Empty)
        {
            throw new DomainValidationException("MilestoneId cannot be empty.");
        }

        DateRangeRules.ValidateDateRange(startDate, dueDate);

        Title = ValidateTitle(title);
        Description = NormalizeOptional(description, 8000, nameof(Description));
        Priority = priority;
        AssigneeId = assigneeId;
        EstimateHours = estimateHours;
        StartDate = UtcDateTime.Normalize(startDate);
        DueDate = UtcDateTime.Normalize(dueDate);
        MilestoneId = milestoneId;
        Tags = NormalizeOptional(tags, 500, nameof(Tags));
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void UpdateDates(DateTime? startDate, DateTime? dueDate, DateTime? utcNow = null)
    {
        DateRangeRules.ValidateDateRange(startDate, dueDate);
        StartDate = UtcDateTime.Normalize(startDate);
        DueDate = UtcDateTime.Normalize(dueDate);
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void UpdateEstimate(decimal? estimateHours, DateTime? utcNow = null)
    {
        if (estimateHours.HasValue && estimateHours.Value < 0m)
        {
            throw new DomainValidationException("EstimateHours cannot be negative.");
        }

        EstimateHours = estimateHours;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void UpdateOrder(int order, DateTime? utcNow = null)
    {
        if (order < 0)
        {
            throw new DomainValidationException("Task order cannot be negative.");
        }

        Order = order;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void UpdateParentTask(
        Guid? parentTaskId,
        IReadOnlyDictionary<Guid, Guid?> projectParentByTaskId,
        DateTime? utcNow = null)
    {
        WorkflowGraphValidator.ValidateNoParentCycle(Id, parentTaskId, projectParentByTaskId);
        ParentTaskId = parentTaskId;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    public void UpdateParentTask(Guid? parentTaskId, DateTime? utcNow = null)
    {
        if (parentTaskId.HasValue)
        {
            if (parentTaskId.Value == Guid.Empty)
            {
                throw new DomainValidationException("ParentTaskId cannot be empty.");
            }

            if (parentTaskId.Value == Id)
            {
                throw new DependencyCycleException("A task cannot be its own parent.", Id, parentTaskId.Value);
            }
        }

        ParentTaskId = parentTaskId;
        UpdatedAt = UtcDateTime.Normalize(utcNow ?? DateTime.UtcNow);
    }

    private static string ValidateTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainValidationException("Task title is required.");
        }

        var trimmed = title.Trim();
        if (trimmed.Length > 200)
        {
            throw new DomainValidationException("Task title cannot exceed 200 characters.");
        }

        return trimmed;
    }

    private static string? NormalizeOptional(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainValidationException($"{fieldName} cannot exceed {maxLength} characters.");
        }

        return trimmed;
    }
}
