using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;

namespace TasksManager.Domain.Tests;

public class TaskItemStageTransitionTests
{
    private static readonly DateTime T1 = new(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime T2 = new(2026, 5, 2, 15, 30, 0, DateTimeKind.Utc);

    private static (Guid ProjectId, Workflow Workflow, WorkflowStage Todo, WorkflowStage InProgress, WorkflowStage Review, WorkflowStage Done, List<WorkflowTransition> Transitions)
        CreateStandardWorkflow(int? inProgressWip = null, int? doneWip = null)
    {
        var workflow = new Workflow("Standard", utcNow: T1);
        var todo = new WorkflowStage(workflow.Id, "Todo", StageCategory.Todo, 0, "#9aa0ab", null);
        var inProgress = new WorkflowStage(workflow.Id, "In Progress", StageCategory.InProgress, 1, "#22d3ee", inProgressWip);
        var review = new WorkflowStage(workflow.Id, "Review", StageCategory.Done, 2, "#8b5cf6", null);
        var done = new WorkflowStage(workflow.Id, "Done", StageCategory.Done, 3, "#a3e635", doneWip);

        var transitions = new List<WorkflowTransition>
        {
            new(workflow.Id, todo.Id, inProgress.Id, "Start"),
            new(workflow.Id, inProgress.Id, done.Id, "Complete"),
            new(workflow.Id, inProgress.Id, review.Id, "Send to Review"),
            new(workflow.Id, review.Id, done.Id, "Approve"),
            new(workflow.Id, done.Id, inProgress.Id, "Reopen"),
            new(workflow.Id, done.Id, todo.Id, "Reset")
        };

        return (Guid.CreateVersion7(), workflow, todo, inProgress, review, done, transitions);
    }

    [Fact]
    public void SetInitialStage_InTodoStage_SetsStageAndNullCompletedAt()
    {
        var (projectId, _, todo, _, _, _, _) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Write specs", T1);

        task.SetInitialStage(todo, 0, T1);

        Assert.Equal(todo.Id, task.StageId);
        Assert.Null(task.CompletedAt);
        Assert.Equal(T1, task.UpdatedAt);
    }

    [Fact]
    public void SetInitialStage_InDoneStage_SetsCompletedAtUtc()
    {
        var (projectId, _, _, _, _, done, _) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Already finished", T1);

        task.SetInitialStage(done, 0, T1);

        Assert.Equal(done.Id, task.StageId);
        Assert.Equal(T1, task.CompletedAt);
        Assert.Equal(DateTimeKind.Utc, task.CompletedAt!.Value.Kind);
    }

    [Fact]
    public void SetInitialStage_WhenWipLimitReached_ThrowsWipLimitExceeded()
    {
        var (projectId, _, _, inProgress, _, _, _) = CreateStandardWorkflow(inProgressWip: 2);
        var task = new TaskItem(projectId, "Blocked task", T1);

        var ex = Assert.Throws<WipLimitExceededException>(() => task.SetInitialStage(inProgress, 2, T1));

        Assert.Equal(inProgress.Id, ex.StageId);
        Assert.Equal(2, ex.WipLimit);
        Assert.Equal(2, ex.CurrentCount);
    }

    [Fact]
    public void SetInitialStage_CalledTwice_ThrowsDomainValidationException()
    {
        var (projectId, _, todo, inProgress, _, _, _) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Double init", T1);
        task.SetInitialStage(todo, 0, T1);

        Assert.Throws<DomainValidationException>(() => task.SetInitialStage(inProgress, 0, T2));
    }

    [Fact]
    public void MoveToStage_AllowedCrossStageTransition_UpdatesStageAndTimestamp()
    {
        var (projectId, _, todo, inProgress, _, _, transitions) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Implement feature", todo, 0, utcNow: T1);

        task.MoveToStage(inProgress, 0, transitions, T2);

        Assert.Equal(inProgress.Id, task.StageId);
        Assert.Null(task.CompletedAt);
        Assert.Equal(T2, task.UpdatedAt);
    }

    [Fact]
    public void MoveToStage_DisallowedTransition_ThrowsWorkflowTransitionException()
    {
        var (projectId, workflow, todo, _, _, done, transitions) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Skip step", todo, 0, utcNow: T1);

        var ex = Assert.Throws<WorkflowTransitionException>(() =>
            task.MoveToStage(done, 0, transitions, T2));

        Assert.Equal(workflow.Id, ex.WorkflowId);
        Assert.Equal(todo.Id, ex.FromStageId);
        Assert.Equal(done.Id, ex.ToStageId);
        Assert.Equal(todo.Id, task.StageId);
    }

    [Fact]
    public void MoveToStage_TransitionFromDifferentWorkflow_ThrowsWorkflowTransitionException()
    {
        var (projectId, _, todo, inProgress, _, _, _) = CreateStandardWorkflow();
        var otherWorkflowId = Guid.CreateVersion7();
        var foreignTransitions = new List<WorkflowTransition>
        {
            new(otherWorkflowId, todo.Id, inProgress.Id, "Wrong Workflow")
        };
        var task = new TaskItem(projectId, "Mismatch workflow", todo, 0, utcNow: T1);

        Assert.Throws<WorkflowTransitionException>(() =>
            task.MoveToStage(inProgress, 0, foreignTransitions, T2));
    }

    [Fact]
    public void MoveToStage_DifferentWorkflowTargetStage_ThrowsWorkflowTransitionException()
    {
        var (projectId, _, todo, _, _, _, _) = CreateStandardWorkflow();
        var otherWorkflow = new Workflow("Other", utcNow: T1);
        var foreignStage = new WorkflowStage(otherWorkflow.Id, "Other InProgress", StageCategory.InProgress, 1);
        var task = new TaskItem(projectId, "Cross workflow", todo, 0, utcNow: T1);
        typeof(TaskItem).GetProperty(nameof(TaskItem.Stage))!.SetValue(task, todo);

        var transitions = new List<WorkflowTransition>
        {
            new(otherWorkflow.Id, todo.Id, foreignStage.Id)
        };

        Assert.Throws<WorkflowTransitionException>(() =>
            task.MoveToStage(foreignStage, 0, transitions, T2));
    }

    [Fact]
    public void MoveToStage_SameStageWithoutSelfLoopTransition_Succeeds()
    {
        var (projectId, _, todo, _, _, _, _) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Reorder in column", todo, 0, utcNow: T1);

        task.MoveToStage(todo, 0, [], T2);

        Assert.Equal(todo.Id, task.StageId);
        Assert.Equal(T2, task.UpdatedAt);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void MoveToStage_SameStageAtOrAboveWipLimit_Succeeds(int currentCount)
    {
        var (projectId, _, todo, inProgress, _, _, transitions) = CreateStandardWorkflow(inProgressWip: 2);
        var task = new TaskItem(projectId, "Already in WIP stage", todo, 0, utcNow: T1);
        task.MoveToStage(inProgress, 1, transitions, T1);

        task.MoveToStage(inProgress, currentCount, [], T2);

        Assert.Equal(inProgress.Id, task.StageId);
        Assert.Equal(T2, task.UpdatedAt);
    }

    [Fact]
    public void MoveToStage_CrossStageAtWipLimit_ThrowsWipLimitExceededException()
    {
        var (projectId, _, todo, inProgress, _, _, transitions) = CreateStandardWorkflow(inProgressWip: 2);
        var task = new TaskItem(projectId, "Blocked by WIP", todo, 0, utcNow: T1);

        var ex = Assert.Throws<WipLimitExceededException>(() =>
            task.MoveToStage(inProgress, 2, transitions, T2));

        Assert.Equal(inProgress.Id, ex.StageId);
        Assert.Equal("In Progress", ex.StageName);
        Assert.Equal(2, ex.WipLimit);
        Assert.Equal(2, ex.CurrentCount);
        Assert.Equal(todo.Id, task.StageId);
    }

    [Fact]
    public void MoveToStage_CrossStageAboveWipLimit_ThrowsWipLimitExceededException()
    {
        var (projectId, _, todo, inProgress, _, _, transitions) = CreateStandardWorkflow(inProgressWip: 2);
        var task = new TaskItem(projectId, "Over WIP", todo, 0, utcNow: T1);

        Assert.Throws<WipLimitExceededException>(() =>
            task.MoveToStage(inProgress, 3, transitions, T2));
    }

    [Fact]
    public void MoveToStage_CrossStageOneBelowWipLimit_Succeeds()
    {
        var (projectId, _, todo, inProgress, _, _, transitions) = CreateStandardWorkflow(inProgressWip: 2);
        var task = new TaskItem(projectId, "Fits WIP", todo, 0, utcNow: T1);

        task.MoveToStage(inProgress, 1, transitions, T2);

        Assert.Equal(inProgress.Id, task.StageId);
    }

    [Fact]
    public void MoveToStage_CrossStageWithNullWipLimit_SucceedsRegardlessOfCount()
    {
        var (projectId, _, todo, inProgress, _, _, transitions) = CreateStandardWorkflow(inProgressWip: null);
        var task = new TaskItem(projectId, "Unlimited stage", todo, 0, utcNow: T1);

        task.MoveToStage(inProgress, 100, transitions, T2);

        Assert.Equal(inProgress.Id, task.StageId);
    }

    [Fact]
    public void MoveToStage_LeavingOverLimitStageToValidStage_Succeeds()
    {
        var (projectId, _, todo, inProgress, _, done, transitions) = CreateStandardWorkflow(inProgressWip: 1);
        var task = new TaskItem(projectId, "Leave crowded stage", todo, 0, utcNow: T1);
        task.MoveToStage(inProgress, 0, transitions, T1);

        task.MoveToStage(done, 0, transitions, T2);

        Assert.Equal(done.Id, task.StageId);
        Assert.Equal(T2, task.CompletedAt);
    }

    [Fact]
    public void MoveToStage_EnteringDoneFromInProgress_SetsCompletedAt()
    {
        var (projectId, _, todo, inProgress, _, done, transitions) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Complete task", todo, 0, utcNow: T1);
        task.MoveToStage(inProgress, 0, transitions, T1);

        task.MoveToStage(done, 0, transitions, T2);

        Assert.Equal(T2, task.CompletedAt);
    }

    [Fact]
    public void MoveToStage_DoneToDone_PreservesOriginalCompletedAt()
    {
        var (projectId, _, todo, inProgress, review, done, transitions) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Review then Done", todo, 0, utcNow: T1);
        task.MoveToStage(inProgress, 0, transitions, T1);
        task.MoveToStage(review, 0, transitions, T1);

        task.MoveToStage(done, 0, transitions, T2);

        Assert.Equal(done.Id, task.StageId);
        Assert.Equal(T1, task.CompletedAt);
    }

    [Fact]
    public void MoveToStage_DoneToDoneWithNullCompletedAt_SetsUtcNow()
    {
        var (projectId, _, _, _, review, done, transitions) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Legacy null completed", review, 0, utcNow: T1);
        typeof(TaskItem).GetProperty(nameof(TaskItem.CompletedAt))!.SetValue(task, null);

        task.MoveToStage(done, 0, transitions, T2);

        Assert.Equal(T2, task.CompletedAt);
    }

    [Fact]
    public void MoveToStage_LeavingDoneToInProgressOrTodo_ClearsCompletedAt()
    {
        var (projectId, _, todo, inProgress, _, done, transitions) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Reopen task", todo, 0, utcNow: T1);
        task.MoveToStage(inProgress, 0, transitions, T1);
        task.MoveToStage(done, 0, transitions, T1);
        Assert.NotNull(task.CompletedAt);

        task.MoveToStage(inProgress, 0, transitions, T2);
        Assert.Null(task.CompletedAt);

        task.MoveToStage(done, 0, transitions, T2);
        Assert.NotNull(task.CompletedAt);

        task.MoveToStage(todo, 0, transitions, T2);
        Assert.Null(task.CompletedAt);
    }

    [Fact]
    public void MoveToStage_CrossStageClearsStaleStageNavigationAndPreservesCompletedAtOnDoneToDone()
    {
        var (projectId, _, _, _, review, done, transitions) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Detached nav", review, 0, utcNow: T1);
        typeof(TaskItem).GetProperty(nameof(TaskItem.Stage))!.SetValue(task, review);

        task.MoveToStage(done, 0, transitions, T2);

        Assert.Equal(done.Id, task.StageId);
        Assert.Null(task.Stage);
        Assert.Equal(T1, task.CompletedAt);
    }

    [Fact]
    public void MoveToStage_CrossWorkflowForgedTransition_AfterConstructorWithNullStageNav_ThrowsWorkflowTransitionException()
    {
        var (projectId, _, todoA, _, _, _, _) = CreateStandardWorkflow();
        var workflowB = new Workflow("Workflow B", utcNow: T1);
        var doneB = new WorkflowStage(workflowB.Id, "Done B", StageCategory.Done, 0);
        var forgedTransitions = new List<WorkflowTransition>
        {
            new(workflowB.Id, todoA.Id, doneB.Id, "Forged")
        };

        var task = new TaskItem(projectId, "Cross workflow after ctor", todoA, 0, utcNow: T1);
        Assert.Null(task.Stage);

        var ex = Assert.Throws<WorkflowTransitionException>(() =>
            task.MoveToStage(doneB, 0, forgedTransitions, T2));

        Assert.Equal(workflowB.Id, ex.WorkflowId);
        Assert.Equal(todoA.Id, ex.FromStageId);
        Assert.Equal(doneB.Id, ex.ToStageId);
        Assert.Equal(todoA.Id, task.StageId);
    }

    [Fact]
    public void MoveToStage_CrossWorkflowForgedTransition_AfterPriorMoveWithNullStageNav_ThrowsWorkflowTransitionException()
    {
        var (projectId, _, todoA, inProgressA, _, _, transitionsA) = CreateStandardWorkflow();
        var workflowB = new Workflow("Workflow B", utcNow: T1);
        var doneB = new WorkflowStage(workflowB.Id, "Done B", StageCategory.Done, 0);
        var forgedTransitions = new List<WorkflowTransition>
        {
            new(workflowB.Id, inProgressA.Id, doneB.Id, "Forged")
        };

        var task = new TaskItem(projectId, "Cross workflow after move", todoA, 0, utcNow: T1);
        task.MoveToStage(inProgressA, 0, transitionsA, T1);
        Assert.Null(task.Stage);

        Assert.Throws<WorkflowTransitionException>(() =>
            task.MoveToStage(doneB, 0, forgedTransitions, T2));
        Assert.Equal(inProgressA.Id, task.StageId);
    }

    [Fact]
    public void MoveToStage_WithCurrentStageOverload_ValidSameWorkflow_SucceedsEvenWhenPrivateWorkflowIdUnset()
    {
        var (projectId, _, todo, inProgress, _, _, transitions) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "EF hydrated simulation", todo, 0, utcNow: T1);

        // Simulate EF Core hydration where Stage nav and non-persisted _workflowId are null.
        typeof(TaskItem).GetField("_workflowId", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(task, null);

        task.MoveToStage(todo, inProgress, 0, transitions, T2);

        Assert.Equal(inProgress.Id, task.StageId);
        Assert.Equal(T2, task.UpdatedAt);
    }

    [Fact]
    public void MoveToStage_WithCurrentStageOverload_MismatchedCurrentStageId_ThrowsWorkflowTransitionException()
    {
        var (projectId, _, todo, inProgress, _, done, transitions) = CreateStandardWorkflow();
        var task = new TaskItem(projectId, "Wrong currentStage", todo, 0, utcNow: T1);

        Assert.Throws<WorkflowTransitionException>(() =>
            task.MoveToStage(inProgress, done, 0, transitions, T2));
        Assert.Equal(todo.Id, task.StageId);
    }

    [Fact]
    public void MoveToStage_WithCurrentStageOverload_CrossWorkflow_ThrowsWorkflowTransitionException()
    {
        var (projectId, _, todoA, _, _, _, _) = CreateStandardWorkflow();
        var workflowB = new Workflow("Workflow B", utcNow: T1);
        var doneB = new WorkflowStage(workflowB.Id, "Done B", StageCategory.Done, 0);
        var forgedTransitions = new List<WorkflowTransition>
        {
            new(workflowB.Id, todoA.Id, doneB.Id, "Forged")
        };

        var task = new TaskItem(projectId, "Cross workflow overload", todoA, 0, utcNow: T1);

        Assert.Throws<WorkflowTransitionException>(() =>
            task.MoveToStage(todoA, doneB, 0, forgedTransitions, T2));
        Assert.Equal(todoA.Id, task.StageId);
    }

    [Fact]
    public void Workflow_AddTransition_ValidAndCrossWorkflowStages_EnforcesWorkflowMembership()
    {
        var wfA = new Workflow("Workflow A", utcNow: T1);
        var stageA1 = new WorkflowStage(wfA.Id, "Todo", StageCategory.Todo, 0);
        var stageA2 = new WorkflowStage(wfA.Id, "Done", StageCategory.Done, 1);

        var wfB = new Workflow("Workflow B", utcNow: T1);
        var stageB1 = new WorkflowStage(wfB.Id, "Other", StageCategory.InProgress, 0);

        var transition = wfA.AddTransition(stageA1, stageA2, "Complete");
        Assert.Single(wfA.Transitions);
        Assert.Equal(wfA.Id, transition.WorkflowId);
        Assert.Equal(stageA1.Id, transition.FromStageId);
        Assert.Equal(stageA2.Id, transition.ToStageId);

        Assert.Throws<DomainValidationException>(() => wfA.AddTransition(stageB1, stageA2));
        Assert.Throws<DomainValidationException>(() => wfA.AddTransition(stageA1, stageB1));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-5)]
    public void NegativeTargetStageProjectTaskCount_InCtorSetInitialStageAndMoveToStage_ThrowsDomainValidationException(int negativeCount)
    {
        var (projectId, _, todo, inProgress, _, _, transitions) = CreateStandardWorkflow(inProgressWip: 1);

        Assert.Throws<DomainValidationException>(() =>
            new TaskItem(projectId, "Negative ctor count", inProgress, targetStageProjectTaskCount: negativeCount, utcNow: T1));

        var uninitializedTask = new TaskItem(projectId, "Uninitialized", T1);
        Assert.Throws<DomainValidationException>(() =>
            uninitializedTask.SetInitialStage(inProgress, negativeCount, T1));

        var validTask = new TaskItem(projectId, "Valid", todo, 0, utcNow: T1);
        Assert.Throws<DomainValidationException>(() =>
            validTask.MoveToStage(todo, negativeCount, [], T2));
        Assert.Throws<DomainValidationException>(() =>
            validTask.MoveToStage(inProgress, negativeCount, transitions, T2));
    }
}
