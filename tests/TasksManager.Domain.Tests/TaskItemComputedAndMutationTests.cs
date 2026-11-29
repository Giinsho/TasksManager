using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;

namespace TasksManager.Domain.Tests;

public class TaskItemComputedAndMutationTests
{
    private static readonly DateTime Now = new(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc);

    private static WorkflowStage CreateStage(StageCategory category = StageCategory.Todo) =>
        new(Guid.CreateVersion7(), category.ToString(), category, 0);

    public static TheoryData<DateTime?, DateTime?> NullDurationCases => new()
    {
        { null, null },
        { new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc), null },
        { null, new DateTime(2026, 5, 5, 0, 0, 0, DateTimeKind.Utc) }
    };

    [Theory]
    [MemberData(nameof(NullDurationCases))]
    public void Duration_WhenStartOrDueNull_ReturnsNull(DateTime? startDate, DateTime? dueDate)
    {
        var stage = CreateStage();
        var task = new TaskItem(
            Guid.CreateVersion7(),
            "Task",
            stage,
            startDate: startDate,
            dueDate: dueDate,
            utcNow: Now);

        Assert.Null(task.Duration);
    }

    [Fact]
    public void Duration_WhenStartEqualsDue_ReturnsZero()
    {
        var date = new DateTime(2026, 5, 5, 0, 0, 0, DateTimeKind.Utc);
        var task = new TaskItem(
            Guid.CreateVersion7(),
            "Zero duration",
            CreateStage(),
            startDate: date,
            dueDate: date,
            utcNow: Now);

        Assert.Equal(TimeSpan.Zero, task.Duration);
    }

    [Fact]
    public void Duration_WhenDueAfterStart_ReturnsExactTimeSpan()
    {
        var start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var due = new DateTime(2026, 5, 6, 0, 0, 0, DateTimeKind.Utc);
        var task = new TaskItem(
            Guid.CreateVersion7(),
            "Five days",
            CreateStage(),
            startDate: start,
            dueDate: due,
            utcNow: Now);

        Assert.Equal(TimeSpan.FromDays(5), task.Duration);
    }

    [Fact]
    public void CheckIsOverdue_WhenDueDateNull_ReturnsFalse()
    {
        var task = new TaskItem(Guid.CreateVersion7(), "No due", CreateStage(), utcNow: Now);

        Assert.False(task.CheckIsOverdue(Now.AddYears(1)));
    }

    [Fact]
    public void CheckIsOverdue_WhenCompletedAtSet_ReturnsFalseEvenIfPastDue()
    {
        var pastDue = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var doneStage = CreateStage(StageCategory.Done);
        var task = new TaskItem(
            Guid.CreateVersion7(),
            "Completed past due",
            doneStage,
            dueDate: pastDue,
            utcNow: Now);

        Assert.NotNull(task.CompletedAt);
        Assert.False(task.CheckIsOverdue(new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void CheckIsOverdue_WhenStageCategoryIsDone_ReturnsFalseEvenIfCompletedAtNull()
    {
        var pastDue = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var doneStage = CreateStage(StageCategory.Done);
        var task = new TaskItem(
            Guid.CreateVersion7(),
            "Done stage null completed",
            doneStage,
            dueDate: pastDue,
            utcNow: Now);

        typeof(TaskItem).GetProperty(nameof(TaskItem.CompletedAt))!.SetValue(task, null);
        typeof(TaskItem).GetProperty(nameof(TaskItem.Stage))!.SetValue(task, doneStage);

        Assert.False(task.CheckIsOverdue(new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void CheckIsOverdue_SameCalendarDayAt235959Utc_ReturnsFalse()
    {
        var due = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);
        var checkAt = new DateTime(2026, 5, 10, 23, 59, 59, DateTimeKind.Utc);
        var task = new TaskItem(
            Guid.CreateVersion7(),
            "Due today",
            CreateStage(StageCategory.InProgress),
            dueDate: due,
            utcNow: Now);

        Assert.False(task.CheckIsOverdue(checkAt));
    }

    [Fact]
    public void CheckIsOverdue_NextCalendarDayAt000000Utc_ReturnsTrue()
    {
        var due = new DateTime(2026, 5, 10, 18, 0, 0, DateTimeKind.Utc);
        var checkAt = new DateTime(2026, 5, 11, 0, 0, 0, DateTimeKind.Utc);
        var task = new TaskItem(
            Guid.CreateVersion7(),
            "Overdue tomorrow",
            CreateStage(StageCategory.InProgress),
            dueDate: due,
            utcNow: Now);

        Assert.True(task.CheckIsOverdue(checkAt));
    }

    [Fact]
    public void LoggedHours_NoEntries_ReturnsZero()
    {
        var task = new TaskItem(Guid.CreateVersion7(), "No time", CreateStage(), utcNow: Now);

        Assert.Equal(0m, task.LoggedHours);
    }

    [Fact]
    public void LoggedHours_MultipleEntries_ReturnsExactDecimalSum()
    {
        var task = new TaskItem(Guid.CreateVersion7(), "Logged", CreateStage(), utcNow: Now);
        task.TimeEntries.Add(new TimeEntry(task.Id, 1.5m, Now));
        task.TimeEntries.Add(new TimeEntry(task.Id, 2.25m, Now));

        Assert.Equal(3.75m, task.LoggedHours);
    }

    [Fact]
    public void UpdateDates_ValidAndInvalidRanges_EnforcesDueGreaterOrEqualStart()
    {
        var task = new TaskItem(Guid.CreateVersion7(), "Schedule", CreateStage(), utcNow: Now);
        var start = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);
        var due = new DateTime(2026, 5, 12, 0, 0, 0, DateTimeKind.Utc);

        task.UpdateDates(start, due, Now);
        Assert.Equal(start, task.StartDate);
        Assert.Equal(due, task.DueDate);

        Assert.Throws<DomainValidationException>(() =>
            task.UpdateDates(due, start, Now));
    }

    [Fact]
    public void UpdateOrder_NegativeValue_ThrowsDomainValidationException()
    {
        var task = new TaskItem(Guid.CreateVersion7(), "Ordered", CreateStage(), utcNow: Now);

        Assert.Throws<DomainValidationException>(() => task.UpdateOrder(-1, Now));

        task.UpdateOrder(0, Now.AddMinutes(5));
        Assert.Equal(0, task.Order);
    }

    [Fact]
    public void UpdateParentTask_CycleDetected_ThrowsDependencyCycleException()
    {
        var stage = CreateStage();
        var projectId = Guid.CreateVersion7();
        var taskA = new TaskItem(projectId, "A", stage, utcNow: Now);
        var taskB = new TaskItem(projectId, "B", stage, parentTaskId: taskA.Id, utcNow: Now);
        var map = new Dictionary<Guid, Guid?>
        {
            [taskA.Id] = null,
            [taskB.Id] = taskA.Id
        };

        Assert.Throws<DependencyCycleException>(() => taskA.UpdateParentTask(taskB.Id, map, Now));
        Assert.Throws<DependencyCycleException>(() => taskA.UpdateParentTask(taskA.Id, Now));
    }

    [Fact]
    public void UpdateDetails_NegativeEstimate_ThrowsDomainValidationException_AndZeroSucceeds()
    {
        var stage = CreateStage();
        var task = new TaskItem(Guid.CreateVersion7(), "Estimate", stage, utcNow: Now);

        Assert.Throws<DomainValidationException>(() =>
            task.UpdateDetails("Estimate", null, TaskPriority.High, null, -0.5m, null, null, null, null, Now));

        task.UpdateDetails("Updated Title", "Details", TaskPriority.Critical, null, 0m, null, null, null, "api,v1", Now.AddHours(1));

        Assert.Equal("Updated Title", task.Title);
        Assert.Equal(0m, task.EstimateHours);
        Assert.Equal(stage.Id, task.StageId);
        Assert.Null(task.CompletedAt);
    }

    [Fact]
    public void ConstructorAndUpdateDetails_EmptyOptionalForeignKeys_ThrowsDomainValidationException()
    {
        var stage = CreateStage();
        var projectId = Guid.CreateVersion7();

        Assert.Throws<DomainValidationException>(() =>
            new TaskItem(projectId, "Empty parent", stage, parentTaskId: Guid.Empty, utcNow: Now));
        Assert.Throws<DomainValidationException>(() =>
            new TaskItem(projectId, "Empty assignee", stage, assigneeId: Guid.Empty, utcNow: Now));
        Assert.Throws<DomainValidationException>(() =>
            new TaskItem(projectId, "Empty milestone", stage, milestoneId: Guid.Empty, utcNow: Now));

        var task = new TaskItem(projectId, "Valid", stage, utcNow: Now);
        Assert.Throws<DomainValidationException>(() =>
            task.UpdateDetails("Valid", null, TaskPriority.Medium, Guid.Empty, null, null, null, null, null, Now));
        Assert.Throws<DomainValidationException>(() =>
            task.UpdateDetails("Valid", null, TaskPriority.Medium, null, null, null, null, Guid.Empty, null, Now));
    }
}
