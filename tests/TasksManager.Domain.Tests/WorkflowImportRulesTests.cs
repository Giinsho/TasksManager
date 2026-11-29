using TasksManager.Domain.Common;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Tests;

public class WorkflowImportRulesTests
{
    private static WorkflowImportSpec CreateValidSpec(
        int? schemaVersion = 1,
        string? name = "Default Workflow",
        IReadOnlyList<WorkflowStageSpec>? stages = null,
        IReadOnlyList<WorkflowTransitionSpec>? transitions = null) =>
        new(
            schemaVersion,
            name,
            "Standard Kanban workflow",
            stages ??
            [
                new WorkflowStageSpec("Todo", StageCategory.Todo, "#9aa0ab", 0, null),
                new WorkflowStageSpec("In Progress", StageCategory.InProgress, "#22d3ee", 1, 3),
                new WorkflowStageSpec("Done", StageCategory.Done, "#a3e635", 2, null)
            ],
            transitions ??
            [
                new WorkflowTransitionSpec("Todo", "In Progress", "Start"),
                new WorkflowTransitionSpec("In Progress", "Done", "Finish")
            ]);

    [Fact]
    public void Validate_ValidWorkflowWithStagesAndTransitions_ReturnsSuccess()
    {
        var result = WorkflowImportRules.Validate(CreateValidSpec());

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_NullSchemaVersion_IsAllowed()
    {
        var result = WorkflowImportRules.Validate(CreateValidSpec(schemaVersion: null));

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(-1)]
    public void Validate_UnsupportedSchemaVersion_ReturnsFailure(int version)
    {
        var result = WorkflowImportRules.Validate(CreateValidSpec(schemaVersion: version));

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_MissingOrWhitespaceName_ReturnsFailure(string? name)
    {
        var result = WorkflowImportRules.Validate(CreateValidSpec(name: name));

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void Validate_NullOrEmptyStages_ReturnsFailure()
    {
        var nullStages = new WorkflowImportSpec(1, "WF", null, null, null);
        var emptyStages = CreateValidSpec(stages: [], transitions: []);

        Assert.False(WorkflowImportRules.Validate(nullStages).IsValid);
        Assert.False(WorkflowImportRules.Validate(emptyStages).IsValid);
    }

    [Fact]
    public void Validate_UndefinedStageCategory_ReturnsFailure()
    {
        var spec = CreateValidSpec(
            stages: [new WorkflowStageSpec("Weird", (StageCategory)99, "#8b5cf6", 0, null)],
            transitions: []);

        var result = WorkflowImportRules.Validate(spec);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_MissingOrWhitespaceStageName_ReturnsFailure()
    {
        var spec = CreateValidSpec(
            stages: [new WorkflowStageSpec("   ", StageCategory.Todo, "#8b5cf6", 0, null)],
            transitions: []);

        var result = WorkflowImportRules.Validate(spec);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_DuplicateStageNamesCaseInsensitive_ReturnsFailure()
    {
        var spec = CreateValidSpec(
            stages:
            [
                new WorkflowStageSpec("Todo", StageCategory.Todo, "#8b5cf6", 0, null),
                new WorkflowStageSpec("todo", StageCategory.InProgress, "#22d3ee", 1, null)
            ],
            transitions: []);

        var result = WorkflowImportRules.Validate(spec);

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("fff")]
    [InlineData("#fff")]
    [InlineData("#12345678")]
    [InlineData("123456")]
    [InlineData("#GGGGGG")]
    [InlineData(" #8b5cf6")]
    public void Validate_InvalidHexColor_ReturnsFailure(string badColor)
    {
        var spec = CreateValidSpec(
            stages: [new WorkflowStageSpec("Todo", StageCategory.Todo, badColor, 0, null)],
            transitions: []);

        var result = WorkflowImportRules.Validate(spec);

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_WipLimitLessOrEqualZero_ReturnsFailure(int badWip)
    {
        var spec = CreateValidSpec(
            stages: [new WorkflowStageSpec("Todo", StageCategory.Todo, "#8b5cf6", 0, badWip)],
            transitions: []);

        Assert.False(WorkflowImportRules.Validate(spec).IsValid);

        var validOne = CreateValidSpec(
            stages: [new WorkflowStageSpec("Todo", StageCategory.Todo, "#8b5cf6", 0, 1)],
            transitions: []);

        Assert.True(WorkflowImportRules.Validate(validOne).IsValid);
    }

    [Fact]
    public void Validate_NegativeStageOrder_ReturnsFailure()
    {
        var spec = CreateValidSpec(
            stages: [new WorkflowStageSpec("Todo", StageCategory.Todo, "#8b5cf6", -1, null)],
            transitions: []);

        Assert.False(WorkflowImportRules.Validate(spec).IsValid);
    }

    [Fact]
    public void Validate_DanglingTransitionFromOrToStage_ReturnsFailure()
    {
        var spec = CreateValidSpec(
            transitions:
            [
                new WorkflowTransitionSpec("Missing", "Done"),
                new WorkflowTransitionSpec("Todo", "Ghost")
            ]);

        var result = WorkflowImportRules.Validate(spec);

        Assert.False(result.IsValid);
        Assert.Equal(2, result.Errors.Count);
    }

    [Fact]
    public void Validate_CaseInsensitiveTransitionStageLookup_Succeeds()
    {
        var spec = CreateValidSpec(
            transitions:
            [
                new WorkflowTransitionSpec("todo", "DONE")
            ]);

        var result = WorkflowImportRules.Validate(spec);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_SelfLoopTransitionCaseInsensitive_ReturnsFailure()
    {
        var spec = CreateValidSpec(
            transitions:
            [
                new WorkflowTransitionSpec("Todo", "todo")
            ]);

        var result = WorkflowImportRules.Validate(spec);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_DuplicateTransitionCaseInsensitive_ReturnsFailure()
    {
        var spec = CreateValidSpec(
            transitions:
            [
                new WorkflowTransitionSpec("Todo", "Done"),
                new WorkflowTransitionSpec("todo", "DONE")
            ]);

        var result = WorkflowImportRules.Validate(spec);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void ValidateAndThrow_InvalidSpec_ThrowsDomainValidationExceptionWithAllErrors()
    {
        var spec = new WorkflowImportSpec(
            99,
            " ",
            null,
            [],
            [new WorkflowTransitionSpec("A", "A")]);

        var ex = Assert.Throws<DomainValidationException>(() => WorkflowImportRules.ValidateAndThrow(spec));

        Assert.True(ex.Errors.Count >= 4);
    }

    [Fact]
    public void Workflow_Clone_DeepCopiesStagesRemapsTransitionsAndMintsNewIds()
    {
        var now = new DateTime(2026, 5, 1, 9, 0, 0, DateTimeKind.Utc);
        var original = new Workflow("Engineering", "Dev flow", isTemplate: false, utcNow: now);
        var todo = new WorkflowStage(original.Id, "Todo", StageCategory.Todo, 0, "#9aa0ab", null);
        var doing = new WorkflowStage(original.Id, "Doing", StageCategory.InProgress, 1, "#22d3ee", 2);
        var done = new WorkflowStage(original.Id, "Done", StageCategory.Done, 2, "#a3e635", null);
        original.Stages.Add(done);
        original.Stages.Add(todo);
        original.Stages.Add(doing);
        original.Transitions.Add(new WorkflowTransition(original.Id, todo.Id, doing.Id, "Start"));
        original.Transitions.Add(new WorkflowTransition(original.Id, doing.Id, done.Id, "Finish"));

        var clone = original.Clone(utcNow: now.AddDays(1));

        Assert.NotEqual(original.Id, clone.Id);
        Assert.Equal("Engineering (Copy)", clone.Name);
        Assert.True(clone.IsTemplate);
        Assert.Equal(3, clone.Stages.Count);
        Assert.Equal(2, clone.Transitions.Count);

        var originalStageIds = original.Stages.Select(s => s.Id).ToHashSet();
        var cloneStageIds = clone.Stages.Select(s => s.Id).ToHashSet();
        Assert.Empty(originalStageIds.Intersect(cloneStageIds));

        foreach (var transition in clone.Transitions)
        {
            Assert.Equal(clone.Id, transition.WorkflowId);
            Assert.Contains(transition.FromStageId, cloneStageIds);
            Assert.Contains(transition.ToStageId, cloneStageIds);
        }
    }

    [Fact]
    public void Validate_DescriptionLengthBoundaries_Accepts1000AndRejects1001()
    {
        var exact1000 = $"  {new string('d', 1000)}  ";
        var over1001 = new string('d', 1001);

        var validSpec = new WorkflowImportSpec(
            1,
            "Valid",
            exact1000,
            [new WorkflowStageSpec("Todo", StageCategory.Todo, "#9aa0ab", 0, null)],
            []);
        var invalidSpec = validSpec with { Description = over1001 };

        Assert.True(WorkflowImportRules.Validate(validSpec).IsValid);

        var invalidResult = WorkflowImportRules.Validate(invalidSpec);
        Assert.False(invalidResult.IsValid);
        Assert.Contains(invalidResult.Errors, e => e.Contains("1000"));
    }

    [Fact]
    public void Validate_TransitionNameLengthBoundaries_Accepts80AndRejects81()
    {
        var exact80 = $"  {new string('t', 80)}  ";
        var over81 = new string('t', 81);

        var validSpec = CreateValidSpec(transitions: [new WorkflowTransitionSpec("Todo", "Done", exact80)]);
        var invalidSpec = CreateValidSpec(transitions: [new WorkflowTransitionSpec("Todo", "Done", over81)]);

        Assert.True(WorkflowImportRules.Validate(validSpec).IsValid);

        var invalidResult = WorkflowImportRules.Validate(invalidSpec);
        Assert.False(invalidResult.IsValid);
        Assert.Contains(invalidResult.Errors, e => e.Contains("80"));
    }
}
