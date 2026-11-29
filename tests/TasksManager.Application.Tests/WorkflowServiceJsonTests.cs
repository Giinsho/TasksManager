using TasksManager.Application.DTOs;
using TasksManager.Application.Tests.Fixtures;
using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Tests;

public sealed class WorkflowServiceJsonTests : IAsyncLifetime
{
    private readonly TestWorkspace _ws = new();

    public Task InitializeAsync() => _ws.InitializeAsync();
    public Task DisposeAsync() => _ws.DisposeAsync();

    [Fact]
    public async Task ExportAndImportWorkflowJson_RoundTripsStagesTransitionsAndWipLimits()
    {
        var created = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "QA Delivery",
            "End-to-end delivery pipeline",
            true,
            [
                new SaveWorkflowStageRequest(null, "Backlog", StageCategory.Todo, "#9aa0ab", 0, null),
                new SaveWorkflowStageRequest(null, "Build", StageCategory.InProgress, "#8b5cf6", 1, 3),
                new SaveWorkflowStageRequest(null, "Shipped", StageCategory.Done, "#a3e635", 2, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Backlog", "Build", "Start"),
                new SaveWorkflowTransitionRequest("Build", "Shipped", "Release")
            ]));

        var json = await _ws.WorkflowService.ExportWorkflowJsonAsync(created.Id);
        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Contains("\"InProgress\"", json);

        var validation = _ws.WorkflowService.ValidateImportJson(json);
        Assert.True(validation.IsValid);
        Assert.Empty(validation.Errors);

        var imported = await _ws.WorkflowService.ImportWorkflowJsonAsync(json, "QA Delivery Imported");
        Assert.NotEqual(created.Id, imported.Id);
        Assert.Equal("QA Delivery Imported", imported.Name);
        Assert.Equal(3, imported.Stages.Count);
        Assert.Equal(2, imported.Transitions.Count);

        var buildStage = imported.Stages.Single(s => s.Name == "Build");
        Assert.Equal(StageCategory.InProgress, buildStage.Category);
        Assert.Equal(3, buildStage.WipLimit);
        Assert.Contains(imported.Transitions, t => t.FromStageName == "Backlog" && t.ToStageName == "Build" && t.Name == "Start");
    }

    [Fact]
    public async Task CloneWorkflow_CreatesIndependentCopyWithStagesAndTransitions()
    {
        var original = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Base Flow",
            "Original desc",
            true,
            [
                new SaveWorkflowStageRequest(null, "Open", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Closed", StageCategory.Done, "#a3e635", 1, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Open", "Closed", "Complete")
            ]));

        var clone = await _ws.WorkflowService.CloneWorkflowAsync(original.Id);
        Assert.NotEqual(original.Id, clone.Id);
        Assert.Equal("Base Flow (Copy)", clone.Name);
        Assert.Equal(2, clone.Stages.Count);
        Assert.Single(clone.Transitions);
        Assert.NotEqual(original.Stages[0].Id, clone.Stages[0].Id);
    }

    [Fact]
    public async Task UpdateAndDeleteWorkflow_ProtectsAssignedProjectsAndStagesWithTasks()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Editable Flow",
            null,
            true,
            [
                new SaveWorkflowStageRequest(null, "Open", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Unused", StageCategory.InProgress, "#fbbf24", 1, 2),
                new SaveWorkflowStageRequest(null, "Closed", StageCategory.Done, "#a3e635", 2, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Open", "Unused"),
                new SaveWorkflowTransitionRequest("Unused", "Closed"),
                new SaveWorkflowTransitionRequest("Open", "Closed")
            ]));

        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Bound", "BND", wf.Id));
        var openStage = wf.Stages.Single(s => s.Name == "Open");
        var unusedStage = wf.Stages.Single(s => s.Name == "Unused");
        var closedStage = wf.Stages.Single(s => s.Name == "Closed");
        var task = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest("Task 1", openStage.Id));

        // Cannot delete workflow in use
        await Assert.ThrowsAsync<DomainValidationException>(() => _ws.WorkflowService.DeleteWorkflowAsync(wf.Id));

        // Cannot remove stage with tasks
        await Assert.ThrowsAsync<DomainValidationException>(() => _ws.WorkflowService.RemoveStageAsync(openStage.Id));

        // Removing empty stage cleans up its transitions
        await _ws.WorkflowService.RemoveStageAsync(unusedStage.Id);
        var afterStageRemove = await _ws.WorkflowService.GetWorkflowByIdAsync(wf.Id);
        Assert.Equal(2, afterStageRemove!.Stages.Count);
        Assert.Single(afterStageRemove.Transitions);

        // Renaming stage via UpdateWorkflowAsync preserves Task.StageId
        var saved = await _ws.WorkflowService.UpdateWorkflowAsync(wf.Id, new SaveWorkflowRequest(
            "Renamed Flow",
            "Updated",
            true,
            [
                new SaveWorkflowStageRequest(openStage.Id, "Backlog", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(closedStage.Id, "Shipped", StageCategory.Done, "#a3e635", 1, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Backlog", "Shipped", "Ship")
            ]));

        Assert.Equal("Renamed Flow", saved.Name);
        var taskDetail = await _ws.TaskService.GetTaskDetailAsync(task.Id);
        Assert.Equal(openStage.Id, taskDetail!.StageId);
        Assert.Equal("Backlog", taskDetail.StageName);
    }

    [Fact]
    public async Task UpdateWorkflow_StageNameSwap_AtoB_And_BtoA_PreservesIdsAndTransitions()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Swap Flow",
            "Pairwise swap test",
            true,
            [
                new SaveWorkflowStageRequest(null, "Alpha", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Beta", StageCategory.InProgress, "#8b5cf6", 1, 3)
            ],
            [
                new SaveWorkflowTransitionRequest("Alpha", "Beta", "Advance")
            ]));

        var alpha = wf.Stages.Single(s => s.Name == "Alpha");
        var beta = wf.Stages.Single(s => s.Name == "Beta");
        var originalTransition = Assert.Single(wf.Transitions);

        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Swap Project", "SWP", wf.Id));
        var task = await _ws.TaskService.CreateTaskAsync(project.Id, new CreateTaskRequest("Task in Alpha", alpha.Id));

        _ws.Time.Advance(TimeSpan.FromMinutes(1));

        var updated = await _ws.WorkflowService.UpdateWorkflowAsync(wf.Id, new SaveWorkflowRequest(
            "Swap Flow",
            "Pairwise swap test",
            true,
            [
                new SaveWorkflowStageRequest(alpha.Id, "Beta", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(beta.Id, "Alpha", StageCategory.InProgress, "#8b5cf6", 1, 3)
            ],
            [
                new SaveWorkflowTransitionRequest("Beta", "Alpha", "Advance")
            ]));

        var fetched = await _ws.WorkflowService.GetWorkflowByIdAsync(wf.Id);
        Assert.NotNull(fetched);
        Assert.Equal(2, updated.Stages.Count);

        var updatedAlphaIdStage = fetched!.Stages.Single(s => s.Id == alpha.Id);
        var updatedBetaIdStage = fetched.Stages.Single(s => s.Id == beta.Id);
        Assert.Equal("Beta", updatedAlphaIdStage.Name);
        Assert.Equal("Alpha", updatedBetaIdStage.Name);

        var transition = Assert.Single(fetched.Transitions);
        Assert.Equal(originalTransition.Id, transition.Id);
        Assert.Equal(alpha.Id, transition.FromStageId);
        Assert.Equal(beta.Id, transition.ToStageId);
        Assert.Equal("Beta", transition.FromStageName);
        Assert.Equal("Alpha", transition.ToStageName);
        Assert.Equal("Advance", transition.Name);

        var taskDetail = await _ws.TaskService.GetTaskDetailAsync(task.Id);
        Assert.Equal(alpha.Id, taskDetail!.StageId);
        Assert.Equal("Beta", taskDetail.StageName);

        var alphaHistory = await _ws.ChangeLogService.GetEntityHistoryAsync("WorkflowStage", alpha.Id.ToString());
        var betaHistory = await _ws.ChangeLogService.GetEntityHistoryAsync("WorkflowStage", beta.Id.ToString());
        Assert.Contains(alphaHistory, h => h.FieldDiffs.Any(d => d.FieldName == "name" && d.NewValue == "Beta"));
        Assert.Contains(betaHistory, h => h.FieldDiffs.Any(d => d.FieldName == "name" && d.NewValue == "Alpha"));
    }

    [Fact]
    public async Task UpdateWorkflow_ThreeStageNameRotation_Succeeds()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Rotation Flow",
            null,
            true,
            [
                new SaveWorkflowStageRequest(null, "A", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "B", StageCategory.InProgress, "#8b5cf6", 1, 2),
                new SaveWorkflowStageRequest(null, "C", StageCategory.Done, "#a3e635", 2, null)
            ],
            [
                new SaveWorkflowTransitionRequest("A", "B", "Step 1"),
                new SaveWorkflowTransitionRequest("B", "C", "Step 2")
            ]));

        var stageA = wf.Stages.Single(s => s.Name == "A");
        var stageB = wf.Stages.Single(s => s.Name == "B");
        var stageC = wf.Stages.Single(s => s.Name == "C");

        // Rotate A -> B -> C -> A while keeping transition IDs intact
        var rotated = await _ws.WorkflowService.UpdateWorkflowAsync(wf.Id, new SaveWorkflowRequest(
            "Rotation Flow",
            null,
            true,
            [
                new SaveWorkflowStageRequest(stageA.Id, "B", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(stageB.Id, "C", StageCategory.InProgress, "#8b5cf6", 1, 2),
                new SaveWorkflowStageRequest(stageC.Id, "A", StageCategory.Done, "#a3e635", 2, null)
            ],
            [
                new SaveWorkflowTransitionRequest("B", "C", "Step 1"),
                new SaveWorkflowTransitionRequest("C", "A", "Step 2")
            ]));

        Assert.Equal("B", rotated.Stages.Single(s => s.Id == stageA.Id).Name);
        Assert.Equal("C", rotated.Stages.Single(s => s.Id == stageB.Id).Name);
        Assert.Equal("A", rotated.Stages.Single(s => s.Id == stageC.Id).Name);
        Assert.Equal(2, rotated.Transitions.Count);
        Assert.Contains(rotated.Transitions, t => t.FromStageId == stageA.Id && t.ToStageId == stageB.Id && t.FromStageName == "B" && t.ToStageName == "C");
        Assert.Contains(rotated.Transitions, t => t.FromStageId == stageB.Id && t.ToStageId == stageC.Id && t.FromStageName == "C" && t.ToStageName == "A");
    }

    [Fact]
    public async Task UpdateWorkflow_DeleteEmptyStageAndRenameAnotherToSameName_Succeeds()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "DeleteAndRename Flow",
            null,
            true,
            [
                new SaveWorkflowStageRequest(null, "Alpha", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Beta", StageCategory.InProgress, "#8b5cf6", 1, null),
                new SaveWorkflowStageRequest(null, "Done", StageCategory.Done, "#a3e635", 2, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Alpha", "Beta"),
                new SaveWorkflowTransitionRequest("Beta", "Done")
            ]));

        var alpha = wf.Stages.Single(s => s.Name == "Alpha");
        var beta = wf.Stages.Single(s => s.Name == "Beta");
        var done = wf.Stages.Single(s => s.Name == "Done");

        // Delete empty "Beta" and rename "Alpha" -> "Beta" in one update
        var updated = await _ws.WorkflowService.UpdateWorkflowAsync(wf.Id, new SaveWorkflowRequest(
            "DeleteAndRename Flow",
            null,
            true,
            [
                new SaveWorkflowStageRequest(alpha.Id, "Beta", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(done.Id, "Done", StageCategory.Done, "#a3e635", 1, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Beta", "Done", "Finish")
            ]));

        Assert.Equal(2, updated.Stages.Count);
        Assert.DoesNotContain(updated.Stages, s => s.Id == beta.Id);
        Assert.Equal("Beta", updated.Stages.Single(s => s.Id == alpha.Id).Name);

        var transition = Assert.Single(updated.Transitions);
        Assert.Equal(alpha.Id, transition.FromStageId);
        Assert.Equal(done.Id, transition.ToStageId);
        Assert.Equal("Finish", transition.Name);
    }

    [Fact]
    public async Task UpdateWorkflow_RenameStageAndAddNewStageWithOldName_Succeeds()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "RenameAndAdd Flow",
            null,
            true,
            [
                new SaveWorkflowStageRequest(null, "Alpha", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Done", StageCategory.Done, "#a3e635", 1, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Alpha", "Done")
            ]));

        var alpha = wf.Stages.Single(s => s.Name == "Alpha");
        var done = wf.Stages.Single(s => s.Name == "Done");

        // Rename existing Alpha -> Beta AND add a brand-new stage named Alpha in the same call
        var updated = await _ws.WorkflowService.UpdateWorkflowAsync(wf.Id, new SaveWorkflowRequest(
            "RenameAndAdd Flow",
            null,
            true,
            [
                new SaveWorkflowStageRequest(null, "Alpha", StageCategory.Todo, "#9aa0ab", 0, null),
                new SaveWorkflowStageRequest(alpha.Id, "Beta", StageCategory.InProgress, "#8b5cf6", 1, 2),
                new SaveWorkflowStageRequest(done.Id, "Done", StageCategory.Done, "#a3e635", 2, null)
            ],
            [
                new SaveWorkflowTransitionRequest("Alpha", "Beta"),
                new SaveWorkflowTransitionRequest("Beta", "Done")
            ]));

        Assert.Equal(3, updated.Stages.Count);
        var updatedOriginal = updated.Stages.Single(s => s.Id == alpha.Id);
        var newlyAdded = updated.Stages.Single(s => s.Name == "Alpha");
        Assert.Equal("Beta", updatedOriginal.Name);
        Assert.NotEqual(alpha.Id, newlyAdded.Id);
        Assert.Equal(2, updated.Transitions.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ not valid json")]
    [InlineData("""{"schemaVersion":2,"name":"Bad","stages":[{"name":"A","category":"Todo","color":"#112233","order":0}],"transitions":[]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","stages":[],"transitions":[]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","stages":[{"name":"A","category":"Bogus","color":"#112233","order":0}],"transitions":[]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","stages":[{"name":"A","category":"99","color":"#112233","order":0}],"transitions":[]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","stages":[{"name":"A","category":99,"color":"#112233","order":0}],"transitions":[]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","stages":[{"name":"A","category":"Todo","color":"red","order":0}],"transitions":[]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","stages":[{"name":"Todo","category":"Todo","color":"#112233","order":0},{"name":"todo","category":"Done","color":"#223344","order":1}],"transitions":[]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","stages":[{"name":"A","category":"Todo","color":"#112233","order":0}],"transitions":[{"fromStageName":"A","toStageName":"Missing"}]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","stages":[{"name":"A","category":"Todo","color":"#112233","order":0}],"transitions":[{"fromStageName":"A","toStageName":"A"}]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","stages":[{"name":"A","category":"Todo","color":"#112233","order":0},{"name":"B","category":"Done","color":"#223344","order":1}],"transitions":[{"fromStageName":"A","toStageName":"B"},{"fromStageName":"a","toStageName":"b"}]}""")]
    public async Task ImportWorkflowJson_RejectsInvalidPayloads(string invalidJson)
    {
        var result = _ws.WorkflowService.ValidateImportJson(invalidJson);
        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);

        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.WorkflowService.ImportWorkflowJsonAsync(invalidJson));
    }
}
