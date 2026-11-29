using TasksManager.Application.DTOs;
using TasksManager.Application.Tests.Fixtures;
using TasksManager.Domain.Common;
using TasksManager.Domain.Enums;

namespace TasksManager.Application.Tests;

public sealed class PeopleRolesAndResourcesTests : IAsyncLifetime
{
    private readonly TestWorkspace _ws = new();

    public Task InitializeAsync() => _ws.InitializeAsync();
    public Task DisposeAsync() => _ws.DisposeAsync();

    [Fact]
    public async Task PeopleAndRoles_EnforceUniqueEmailAndProtectRolesInUse()
    {
        var p1 = await _ws.PeopleService.CreatePersonAsync(new SavePersonRequest("Alice", "alice@acme.local", "Dev", "#22d3ee", 40m));
        // Duplicate email rejected
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.PeopleService.CreatePersonAsync(new SavePersonRequest("Alice2", "ALICE@acme.local")));

        // Multiple null emails are allowed (filtered unique index WHERE [Email] IS NOT NULL)
        var pNull1 = await _ws.PeopleService.CreatePersonAsync(new SavePersonRequest("Guest One", null));
        var pNull2 = await _ws.PeopleService.CreatePersonAsync(new SavePersonRequest("Guest Two", null));
        Assert.NotEqual(pNull1.Id, pNull2.Id);

        var role = await _ws.PeopleService.CreateRoleAsync(new SaveRoleRequest("Architect", "#8b5cf6", "System design"));
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.PeopleService.CreateRoleAsync(new SaveRoleRequest("architect", "#22d3ee")));

        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Flow", null, true,
            [new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null)],
            []));
        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("P", "P1", wf.Id));
        var member = await _ws.PeopleService.AddProjectMemberAsync(project.Id, new AddProjectMemberRequest(p1.Id, role.Id));

        // Role in use cannot be deleted
        await Assert.ThrowsAsync<DomainValidationException>(() => _ws.PeopleService.DeleteRoleAsync(role.Id));

        await _ws.PeopleService.RemoveProjectMemberAsync(member.Id);
        await _ws.PeopleService.DeleteRoleAsync(role.Id);
        Assert.Empty(await _ws.PeopleService.GetRolesAsync());
    }

    [Fact]
    public async Task ProjectMember_LeaveAndRejoin_RespectsFilteredUniqueIndex()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Flow", null, true,
            [new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null)],
            []));
        var project = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Team", "TM", wf.Id, Status: ProjectStatus.Active));
        var person = await _ws.PeopleService.CreatePersonAsync(new SavePersonRequest("Bob", "bob@acme.local"));
        var role = await _ws.PeopleService.CreateRoleAsync(new SaveRoleRequest("Engineer", "#22d3ee"));

        var firstJoin = await _ws.PeopleService.AddProjectMemberAsync(project.Id, new AddProjectMemberRequest(
            person.Id, role.Id, _ws.Time.GetUtcNow().UtcDateTime.AddDays(-10), 50));

        // Duplicate active membership rejected
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.PeopleService.AddProjectMemberAsync(project.Id, new AddProjectMemberRequest(person.Id, role.Id)));

        // Leave project (cannot leave before JoinedAt)
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.PeopleService.LeaveProjectAsync(firstJoin.Id, firstJoin.JoinedAt.AddDays(-1)));

        var left = await _ws.PeopleService.LeaveProjectAsync(firstJoin.Id, firstJoin.JoinedAt.AddDays(5));
        Assert.False(left.IsActive);
        Assert.NotNull(left.LeftAt);

        // Rejoin creates a second active row alongside historical departed row
        var secondJoin = await _ws.PeopleService.AddProjectMemberAsync(project.Id, new AddProjectMemberRequest(
            person.Id, role.Id, firstJoin.JoinedAt.AddDays(7), 75));
        Assert.True(secondJoin.IsActive);

        var allHistory = await _ws.PeopleService.GetProjectMembersAsync(project.Id, includeLeft: true);
        Assert.Equal(2, allHistory.Count);
        var activeOnly = await _ws.PeopleService.GetProjectMembersAsync(project.Id, includeLeft: false);
        Assert.Single(activeOnly);
    }

    [Fact]
    public async Task GetPersonWorkloads_AggregatesActiveProjectsOverAllocationTasksAndHours()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Flow", null, true,
            [
                new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Done", StageCategory.Done, "#a3e635", 1, null)
            ],
            [new SaveWorkflowTransitionRequest("Todo", "Done")]));
        var todo = wf.Stages.Single(s => s.Category == StageCategory.Todo);
        var done = wf.Stages.Single(s => s.Category == StageCategory.Done);

        var activeProj = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Active", "ACT", wf.Id, Status: ProjectStatus.Active));
        var planningProj = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Plan", "PLN", wf.Id, Status: ProjectStatus.Planning));
        var completedProj = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Completed", "CMP", wf.Id, Status: ProjectStatus.Completed));
        var archivedProj = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Archived", "ARC", wf.Id, Status: ProjectStatus.Archived));

        var person = await _ws.PeopleService.CreatePersonAsync(new SavePersonRequest("Elena", "elena@acme.local", CapacityHoursPerWeek: 40m));
        var role = await _ws.PeopleService.CreateRoleAsync(new SaveRoleRequest("Lead", "#8b5cf6"));

        // 70% + 50% on Active & Planning = 120% (over-allocated!)
        // 80% on Completed & 90% on Archived must be excluded from active allocation
        // Departed member on Active must also be excluded
        await _ws.PeopleService.AddProjectMemberAsync(activeProj.Id, new AddProjectMemberRequest(person.Id, role.Id, _ws.Time.GetUtcNow().UtcDateTime.AddDays(-5), 70));
        await _ws.PeopleService.AddProjectMemberAsync(planningProj.Id, new AddProjectMemberRequest(person.Id, role.Id, _ws.Time.GetUtcNow().UtcDateTime.AddDays(-2), 50));
        await _ws.PeopleService.AddProjectMemberAsync(completedProj.Id, new AddProjectMemberRequest(person.Id, role.Id, _ws.Time.GetUtcNow().UtcDateTime.AddDays(-20), 80));
        await _ws.PeopleService.AddProjectMemberAsync(archivedProj.Id, new AddProjectMemberRequest(person.Id, role.Id, _ws.Time.GetUtcNow().UtcDateTime.AddDays(-20), 90));

        // Open overdue task + open future task + done task + task on completed project
        var tOverdue = await _ws.TaskService.CreateTaskAsync(activeProj.Id, new CreateTaskRequest(
            "Overdue", todo.Id, AssigneeId: person.Id, EstimateHours: 6.5m, DueDate: _ws.Time.GetUtcNow().UtcDateTime.AddDays(-2)));
        var tOpen = await _ws.TaskService.CreateTaskAsync(planningProj.Id, new CreateTaskRequest(
            "Open", todo.Id, AssigneeId: person.Id, EstimateHours: 4.25m, DueDate: _ws.Time.GetUtcNow().UtcDateTime.AddDays(5)));
        var tDone = await _ws.TaskService.CreateTaskAsync(activeProj.Id, new CreateTaskRequest(
            "Done", done.Id, AssigneeId: person.Id, EstimateHours: 10m));
        await _ws.TaskService.CreateTaskAsync(completedProj.Id, new CreateTaskRequest(
            "CompletedProjTask", todo.Id, AssigneeId: person.Id, EstimateHours: 20m));

        await _ws.TaskService.LogTimeAsync(tOverdue.Id, new LogTimeRequest(2.25m, _ws.Time.GetUtcNow().UtcDateTime, person.Id));
        await _ws.TaskService.LogTimeAsync(tDone.Id, new LogTimeRequest(8.50m, _ws.Time.GetUtcNow().UtcDateTime, person.Id));

        var workloads = await _ws.PeopleService.GetPersonWorkloadsAsync();
        var w = Assert.Single(workloads);
        Assert.Equal(120, w.TotalAllocationPercent);
        Assert.True(w.IsOverAllocated);
        Assert.Equal(48.00m, w.AllocatedWeeklyHours);
        Assert.Equal(2, w.ActiveProjects.Count);
        Assert.Equal(2, w.OpenTaskCount);
        Assert.Equal(1, w.OverdueTaskCount);
        Assert.Equal(10.75m, w.OpenEstimatedHours);
        Assert.Equal(10.75m, w.TotalLoggedHours);
    }

    [Fact]
    public async Task ResourcesAndAllocations_CalculateUtilizationAndProtectAllocatedResources()
    {
        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Flow", null, true,
            [new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null)],
            []));
        var p1 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("P1", "P1", wf.Id, Status: ProjectStatus.Active));
        var p2 = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("P2", "P2", wf.Id, Status: ProjectStatus.Planning));

        var res = await _ws.ResourceService.CreateResourceAsync(new SaveResourceRequest(
            "Cloud Budget", ResourceType.Budget, 1000m, "USD", 1.5m));

        var a1 = await _ws.ResourceService.AllocateResourceAsync(p1.Id, new SaveResourceAllocationRequest(res.Id, 750m));
        var a2 = await _ws.ResourceService.AllocateResourceAsync(p2.Id, new SaveResourceAllocationRequest(res.Id, 500m));

        // Resource cannot be deleted while allocated
        await Assert.ThrowsAsync<DomainValidationException>(() => _ws.ResourceService.DeleteResourceAsync(res.Id));

        var utils = await _ws.ResourceService.GetResourcesWithUtilizationAsync();
        var u = Assert.Single(utils);
        Assert.Equal(1250m, u.TotalAllocatedAmount);
        Assert.Equal(-250m, u.RemainingCapacity);
        Assert.Equal(125.0m, u.UtilizationPercent);
        Assert.True(u.IsOverAllocated);
        Assert.Equal(1875.00m, u.TotalEstimatedCost);
        Assert.Equal(2, u.ActiveAllocationCount);

        await _ws.ResourceService.DeleteAllocationAsync(a1.Id);
        await _ws.ResourceService.DeleteAllocationAsync(a2.Id);
        await _ws.ResourceService.DeleteResourceAsync(res.Id);
        Assert.Empty(await _ws.ResourceService.GetResourcesWithUtilizationAsync());
    }

    [Fact]
    public async Task ResourceService_ValidatesInputsDateRangesDeleteProtectionAndOverAllocationEdgeCases()
    {
        // Reject negative capacity and negative cost on create
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ResourceService.CreateResourceAsync(new SaveResourceRequest("Bad Cap", ResourceType.Equipment, -1m, "units", 10m)));
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ResourceService.CreateResourceAsync(new SaveResourceRequest("Bad Cost", ResourceType.License, 5m, "seats", -0.01m)));

        var wf = await _ws.WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Flow", null, true,
            [new SaveWorkflowStageRequest(null, "Todo", StageCategory.Todo, "#22d3ee", 0, null)],
            []));

        var activeProj = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Active", "ACT", wf.Id, Status: ProjectStatus.Active));
        var onHoldProj = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Hold", "HLD", wf.Id, Status: ProjectStatus.OnHold));
        var completedProj = await _ws.ProjectService.CreateProjectAsync(new CreateProjectRequest("Done", "DON", wf.Id, Status: ProjectStatus.Completed));

        var res = await _ws.ResourceService.CreateResourceAsync(new SaveResourceRequest(
            "GPU Nodes", ResourceType.Equipment, 8m, "nodes", 100m));

        // Reject negative capacity/cost on update
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ResourceService.UpdateResourceAsync(res.Id, new SaveResourceRequest("GPU Nodes", ResourceType.Equipment, -5m, "nodes", 100m)));
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ResourceService.UpdateResourceAsync(res.Id, new SaveResourceRequest("GPU Nodes", ResourceType.Equipment, 8m, "nodes", -1m)));

        var start = new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc);
        var invalidEnd = start.AddDays(-1);
        var validEnd = start.AddDays(5);

        // Reject EndDate < StartDate and non-positive amount on AllocateResourceAsync
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ResourceService.AllocateResourceAsync(activeProj.Id, new SaveResourceAllocationRequest(res.Id, 4m, start, invalidEnd)));
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ResourceService.AllocateResourceAsync(activeProj.Id, new SaveResourceAllocationRequest(res.Id, 0m, start, validEnd)));

        // Active (6) + OnHold (5) = 11 / 8 = 137.5% over-allocated; Completed (10) excluded from active utilization
        var allocActive = await _ws.ResourceService.AllocateResourceAsync(activeProj.Id, new SaveResourceAllocationRequest(res.Id, 6m, start, validEnd));
        var allocHold = await _ws.ResourceService.AllocateResourceAsync(onHoldProj.Id, new SaveResourceAllocationRequest(res.Id, 5m, start, validEnd));
        var allocCompleted = await _ws.ResourceService.AllocateResourceAsync(completedProj.Id, new SaveResourceAllocationRequest(res.Id, 10m, start, validEnd));

        // Reject EndDate < StartDate on UpdateAllocationAsync
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _ws.ResourceService.UpdateAllocationAsync(allocActive.Id, new SaveResourceAllocationRequest(res.Id, 6m, start, invalidEnd)));

        var utils = await _ws.ResourceService.GetResourcesWithUtilizationAsync();
        var util = Assert.Single(utils);
        Assert.Equal(11m, util.TotalAllocatedAmount);
        Assert.Equal(-3m, util.RemainingCapacity);
        Assert.Equal(137.5m, util.UtilizationPercent);
        Assert.True(util.IsOverAllocated);
        Assert.Equal(1100.00m, util.TotalEstimatedCost);
        Assert.Equal(2, util.ActiveAllocationCount);

        // Even after removing active/on-hold allocations, remaining Completed project allocation blocks deletion
        await _ws.ResourceService.DeleteAllocationAsync(allocActive.Id);
        await _ws.ResourceService.DeleteAllocationAsync(allocHold.Id);
        await Assert.ThrowsAsync<DomainValidationException>(() => _ws.ResourceService.DeleteResourceAsync(res.Id));

        await _ws.ResourceService.DeleteAllocationAsync(allocCompleted.Id);
        await _ws.ResourceService.DeleteResourceAsync(res.Id);
    }
}
