using Bunit;
using Microsoft.AspNetCore.Components;
using TasksManager.Application.DTOs;
using TasksManager.Domain.Enums;
using TasksManager.Web.Components.ProjectTabs;

namespace TasksManager.Web.Tests;

public class TeamResourcesWorkflowTests : M4TestBase
{
    // --- F8: PeopleTab ---

    [Fact]
    public async Task PeopleTab_RendersSeededMembersAndOverAllocatedBadge()
    {
        var tmc = await GetProjectAsync("TMC");
        var members = await PeopleService.GetProjectMembersAsync(tmc.Id, includeLeft: true);
        var hannah = members.Single(m => m.PersonName == "Hannah Brooks");
        var marcus = members.Single(m => m.PersonName == "Marcus Chen");

        var cut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Elena Vance", cut.Markup);
            Assert.Contains("Over-allocated", cut.Markup);
            Assert.Contains("Hannah Brooks", cut.Markup);
            Assert.NotEmpty(cut.FindAll($"[data-testid='leave-member-{marcus.Id}']"));
            Assert.Empty(cut.FindAll($"[data-testid='leave-member-{hannah.Id}']"));
        });
    }

    [Fact]
    public async Task PeopleTab_AddMember_AddsPersonWithRoleAndPersistsToSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var newPerson = await PeopleService.CreatePersonAsync(new SavePersonRequest("Alex Rivera", Title: "DevOps Engineer"));
        var role = await GetRoleByNameAsync("Backend Engineer");
        var changed = 0;

        var cut = Render<PeopleTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-member-btn]")));

        cut.Find("[data-testid=add-member-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add member")));

        cut.Find("#pm-person").Change(newPerson.Id.ToString());
        cut.Find("#pm-role").Change(role.Id.ToString());
        cut.Find("#pm-alloc").Change("50");
        cut.Find("#pm-joined").Change("2026-11-20");

        FindDialog(cut, "Add member").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("Alex Rivera", cut.Markup);
            Assert.True(changed >= 1);
        });

        var persisted = (await PeopleService.GetProjectMembersAsync(tmc.Id))
            .Single(m => m.PersonId == newPerson.Id);
        Assert.Equal(50, persisted.AllocationPercent);
        Assert.Equal(role.Id, persisted.RoleId);
    }

    [Fact]
    public async Task PeopleTab_EditMember_UpdatesRoleAllocationAndDates()
    {
        var tmc = await GetProjectAsync("TMC");
        var lucas = (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.PersonName == "Lucas Meyer");
        var techLead = await GetRoleByNameAsync("Tech Lead");

        var cut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='edit-member-{lucas.Id}']")));

        cut.Find($"[data-testid='edit-member-{lucas.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit member")));

        cut.Find("#pm-role").Change(techLead.Id.ToString());
        cut.Find("#pm-alloc").Change("80");
        cut.Find("#pm-joined").Change("2026-11-01");

        FindDialog(cut, "Edit member").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("80%", cut.Markup);
        });

        var persisted = (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.Id == lucas.Id);
        Assert.Equal(techLead.Id, persisted.RoleId);
        Assert.Equal(80, persisted.AllocationPercent);
        Assert.Equal(new DateTime(2026, 11, 1), persisted.JoinedAt.Date);
    }

    [Fact]
    public async Task PeopleTab_LeaveMember_UsesConfirmDialogAndMarksLeftInSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var marcus = (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.PersonName == "Marcus Chen");

        var cut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='leave-member-{marcus.Id}']")));

        cut.Find($"[data-testid='leave-member-{marcus.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Mark Member as Left")));

        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Empty(cut.FindAll($"[data-testid='leave-member-{marcus.Id}']"));
        });

        var persisted = (await PeopleService.GetProjectMembersAsync(tmc.Id, includeLeft: true)).Single(m => m.Id == marcus.Id);
        Assert.False(persisted.IsActive);
        Assert.NotNull(persisted.LeftAt);
    }

    [Fact]
    public async Task PeopleTab_RemoveMember_UsesConfirmDialogAndDeletesFromSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var marcus = (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.PersonName == "Marcus Chen");

        var cut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='remove-member-{marcus.Id}']")));

        cut.Find($"[data-testid='remove-member-{marcus.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Remove Project Member")));

        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll($"[data-testid='remove-member-{marcus.Id}']"));
            Assert.DoesNotContain("Marcus Chen", cut.Markup);
        });

        var members = await PeopleService.GetProjectMembersAsync(tmc.Id, includeLeft: true);
        Assert.DoesNotContain(members, m => m.Id == marcus.Id);
    }

    [Fact]
    public async Task PeopleTab_ShowLeftMembersToggle_FiltersDepartedMembers()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () => Assert.Contains("Hannah Brooks", cut.Markup));

        cut.Find("[data-testid=people-include-left]").Change(false);
        await WaitForAssertionAsync(cut, () => Assert.DoesNotContain("Hannah Brooks", cut.Markup));

        cut.Find("[data-testid=people-include-left]").Change(true);
        await WaitForAssertionAsync(cut, () => Assert.Contains("Hannah Brooks", cut.Markup));
    }

    [Fact]
    public async Task PeopleTab_AddDropdown_ExcludesActiveMembersAndIncludesLeftMember()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-member-btn]")));

        cut.Find("[data-testid=add-member-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#pm-person")));

        var optionsText = cut.Find("#pm-person").TextContent;
        Assert.DoesNotContain("Elena Vance", optionsText);
        Assert.DoesNotContain("Marcus Chen", optionsText);
        Assert.DoesNotContain("Priya Nair", optionsText);
        Assert.DoesNotContain("Lucas Meyer", optionsText);
        Assert.Contains("Hannah Brooks", optionsText);
    }

    [Fact]
    public async Task PeopleTab_Validation_RequiredFieldsAllocationBoundsAndLeftBeforeJoined()
    {
        var tmc = await GetProjectAsync("TMC");
        var hannah = await GetPersonByNameAsync("Hannah Brooks");
        var lucas = (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.PersonName == "Lucas Meyer");
        var role = await GetRoleByNameAsync("Product Manager");

        var cut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-member-btn]")));

        // Add validation: missing person/role and out-of-range allocation
        cut.Find("[data-testid=add-member-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add member")));

        cut.Find("#pm-alloc").Change("150");
        FindDialog(cut, "Add member").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=member-form-errors]").TextContent;
            Assert.Contains("Person is required.", err);
            Assert.Contains("Role is required.", err);
            Assert.Contains("Allocation must be between 0 and 100.", err);
        });

        cut.Find("#pm-person").Change(hannah.Id.ToString());
        cut.Find("#pm-role").Change(role.Id.ToString());
        cut.Find("#pm-alloc").Change("-5");
        FindDialog(cut, "Add member").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Allocation must be between 0 and 100.", cut.Find("[data-testid=member-form-errors]").TextContent));

        FindDialog(cut, "Add member").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // Edit validation: LeftAt < JoinedAt
        cut.Find($"[data-testid='edit-member-{lucas.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit member")));

        cut.Find("#pm-joined").Change("2026-10-15");
        cut.Find("#pm-left").Change("2026-10-01");
        FindDialog(cut, "Edit member").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=member-form-errors]").TextContent;
            Assert.Contains("cannot be earlier than JoinedAt", err);
        });

        // Edit validation: blank JoinedAt
        cut.Find("#pm-joined").Change(string.Empty);
        FindDialog(cut, "Edit member").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Joined date is required.", cut.Find("[data-testid=member-form-errors]").TextContent));
    }

    [Fact]
    public async Task PeopleTab_RejoinByClearingLeftAt_AndAllocationZeroAndHundredBounds_Succeed()
    {
        var tmc = await GetProjectAsync("TMC");
        var hannah = (await PeopleService.GetProjectMembersAsync(tmc.Id, includeLeft: true))
            .Single(m => m.PersonName == "Hannah Brooks");
        Assert.False(hannah.IsActive);

        var cut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='edit-member-{hannah.Id}']")));

        // Clear LeftAt + set allocation = 0
        cut.Find($"[data-testid='edit-member-{hannah.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit member")));
        cut.Find("#pm-left").Change(string.Empty);
        cut.Find("#pm-alloc").Change("0");
        FindDialog(cut, "Edit member").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.NotEmpty(cut.FindAll($"[data-testid='leave-member-{hannah.Id}']"));
            Assert.Contains("0%", cut.Markup);
        });

        var rejoined = (await PeopleService.GetProjectMembersAsync(tmc.Id, includeLeft: true)).Single(m => m.Id == hannah.Id);
        Assert.True(rejoined.IsActive);
        Assert.Null(rejoined.LeftAt);
        Assert.Equal(0, rejoined.AllocationPercent);

        // Set allocation = 100 boundary
        cut.Find($"[data-testid='edit-member-{hannah.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit member")));
        cut.Find("#pm-alloc").Change("100");
        FindDialog(cut, "Edit member").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("100%", cut.Markup);
        });
        Assert.Equal(100, (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.Id == hannah.Id).AllocationPercent);
    }

    [Fact]
    public async Task PeopleTab_ReAddLeftMember_DuplicateActiveConflict_ConfirmCancel_RefreshToken_AndEmptyState()
    {
        var tmc = await GetProjectAsync("TMC");
        var hannah = await GetPersonByNameAsync("Hannah Brooks");
        var marcus = (await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.PersonName == "Marcus Chen");
        var role = await GetRoleByNameAsync("Product Manager");

        var cut = Render<PeopleTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 0));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=add-member-btn]")));

        // 1. ConfirmDialog Cancel on Leave & Remove preserves Marcus active
        cut.Find($"[data-testid='leave-member-{marcus.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Mark Member as Left")));
        cut.Find("[data-testid=cancel-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.True((await PeopleService.GetProjectMembersAsync(tmc.Id)).Single(m => m.Id == marcus.Id).IsActive);

        cut.Find($"[data-testid='remove-member-{marcus.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Remove Project Member")));
        cut.Find("[data-testid=cancel-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.Contains(await PeopleService.GetProjectMembersAsync(tmc.Id), m => m.Id == marcus.Id);

        // 2. Duplicate-active conflict when Hannah becomes active concurrently before submit
        cut.Find("[data-testid=add-member-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Add member")));
        cut.Find("#pm-person").Change(hannah.Id.ToString());
        cut.Find("#pm-role").Change(role.Id.ToString());

        await PeopleService.AddProjectMemberAsync(tmc.Id, new AddProjectMemberRequest(hannah.Id, role.Id, AllocationPercent: 25));

        FindDialog(cut, "Add member").QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("already an active member", cut.Find("[data-testid=member-form-errors]").TextContent, StringComparison.OrdinalIgnoreCase));
        FindDialog(cut, "Add member").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // 3. RefreshToken reload picks up newly added member
        var alex = await PeopleService.CreatePersonAsync(new SavePersonRequest("Alex Refresh"));
        await PeopleService.AddProjectMemberAsync(tmc.Id, new AddProjectMemberRequest(alex.Id, role.Id));
        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 1));
        await WaitForAssertionAsync(cut, () => Assert.Contains("Alex Refresh", cut.Markup));

        // 4. Empty-members state on fresh project
        var wf = await GetWorkflowByNameAsync("Software Delivery");
        var emptyProj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("No Team", "NTM", wf.Id));
        var emptyCut = Render<PeopleTab>(p => p.Add(x => x.ProjectId, emptyProj.Id));
        await WaitForAssertionAsync(emptyCut, () => Assert.Contains("No members", emptyCut.Find("[data-testid=empty-state]").TextContent));
    }

    // --- F9: ResourcesTab ---

    [Fact]
    public async Task ResourcesTab_RendersSeededAllocationsRemainingCapacityAndCost()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<ResourcesTab>(p => p.Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("CI Build Runner Pool", cut.Markup);
            Assert.Contains("Q4 Cloud Infrastructure", cut.Markup);
            Assert.Contains("JetBrains Team Licenses", cut.Markup);
            Assert.Contains("4 runners remaining", cut.Markup);
            Assert.Contains("Estimated cost", cut.Markup);
        });
    }

    [Fact]
    public async Task ResourcesTab_CatalogCreateAndEdit_HandlesStackedModalsAndPersists()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<ResourcesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=manage-resources-btn]")));

        cut.Find("[data-testid=manage-resources-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Manage Resources")));

        cut.Find("[data-testid=catalog-new-resource-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Resource")));

        var newModal = FindDialog(cut, "New Resource");
        newModal.QuerySelector("#res-name")!.Change("Staging Kubernetes Cluster");
        newModal.QuerySelector("#res-type")!.Change(ResourceType.Equipment.ToString());
        newModal.QuerySelector("#res-cap")!.Change("12");
        newModal.QuerySelector("#res-unit")!.Change("nodes");
        newModal.QuerySelector("#res-cost")!.Change("45");
        newModal.QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[aria-label='New Resource']"));
            Assert.Contains("Staging Kubernetes Cluster", FindDialog(cut, "Manage Resources").TextContent);
        });

        var created = await GetResourceByNameAsync("Staging Kubernetes Cluster");
        Assert.Equal(12m, created.Capacity);

        cut.Find($"[data-testid='edit-resource-{created.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit Resource")));

        var editModal = FindDialog(cut, "Edit Resource");
        editModal.QuerySelector("#res-cap")!.Change("16");
        editModal.QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[aria-label='Edit Resource']"));
        });

        var updated = await GetResourceByNameAsync("Staging Kubernetes Cluster");
        Assert.Equal(16m, updated.Capacity);
    }

    [Fact]
    public async Task ResourcesTab_DeleteUnallocatedResource_ExternalDesignRetainer_Succeeds()
    {
        var tmc = await GetProjectAsync("TMC");
        var retainer = await GetResourceByNameAsync("External Design Retainer");

        var cut = Render<ResourcesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=manage-resources-btn]")));

        cut.Find("[data-testid=manage-resources-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='delete-resource-{retainer.Id}']")));

        cut.Find($"[data-testid='delete-resource-{retainer.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Resource")));

        FindDialog(cut, "Delete Resource").QuerySelector("[data-testid=confirm-btn]")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[aria-label='Delete Resource']"));
            Assert.DoesNotContain("External Design Retainer", FindDialog(cut, "Manage Resources").TextContent);
        });

        var all = await ResourceService.GetResourcesWithUtilizationAsync();
        Assert.DoesNotContain(all, r => r.Id == retainer.Id);
    }

    [Fact]
    public async Task ResourcesTab_DeleteAllocatedResource_BlockedInCatalogError()
    {
        var tmc = await GetProjectAsync("TMC");
        var runnerPool = await GetResourceByNameAsync("CI Build Runner Pool");

        var cut = Render<ResourcesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=manage-resources-btn]")));

        cut.Find("[data-testid=manage-resources-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='delete-resource-{runnerPool.Id}']")));

        cut.Find($"[data-testid='delete-resource-{runnerPool.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Resource")));

        FindDialog(cut, "Delete Resource").QuerySelector("[data-testid=confirm-btn]")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[aria-label='Delete Resource']"));
            Assert.NotNull(FindDialog(cut, "Manage Resources"));
            var err = cut.Find("[data-testid=catalog-error]").TextContent;
            Assert.Contains("allocations", err, StringComparison.OrdinalIgnoreCase);
        });

        var stillExists = await GetResourceByNameAsync("CI Build Runner Pool");
        Assert.Equal(runnerPool.Id, stillExists.Id);
    }

    [Fact]
    public async Task ResourcesTab_AllocateEditAndDeleteAllocation_UpdatesDomAndSqlite()
    {
        var tmc = await GetProjectAsync("TMC");
        var retainer = await GetResourceByNameAsync("External Design Retainer");
        var cut = Render<ResourcesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=allocate-resource-btn]")));

        cut.Find("[data-testid=allocate-resource-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Allocate resource")));

        Assert.Equal("1", cut.Find("#ra-amt").GetAttribute("value"));
        cut.Find("#ra-res").Change(retainer.Id.ToString());
        cut.Find("#ra-amt").Change("10");
        cut.Find("#ra-s").Change("2026-12-01");
        cut.Find("#ra-e").Change("2026-12-20");
        cut.Find("#ra-n").Change("UX review hours");

        FindDialog(cut, "Allocate resource").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[role='dialog']"));
            Assert.Contains("External Design Retainer", cut.Markup);
        });

        var alloc = (await ResourceService.GetProjectAllocationsAsync(tmc.Id)).Single(a => a.ResourceId == retainer.Id);
        Assert.Equal(10m, alloc.AllocatedAmount);

        cut.Find($"[data-testid='edit-alloc-{alloc.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Edit allocation")));
        cut.Find("#ra-amt").Change("15");
        FindDialog(cut, "Edit allocation").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        var updatedAlloc = (await ResourceService.GetProjectAllocationsAsync(tmc.Id)).Single(a => a.Id == alloc.Id);
        Assert.Equal(15m, updatedAlloc.AllocatedAmount);

        cut.Find($"[data-testid='delete-alloc-{alloc.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Allocation")));
        cut.Find("[data-testid=confirm-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll($"[data-testid='delete-alloc-{alloc.Id}']")));
        Assert.DoesNotContain(await ResourceService.GetProjectAllocationsAsync(tmc.Id), a => a.Id == alloc.Id);
    }

    [Fact]
    public async Task ResourcesTab_AllocationValidation_ZeroAmountAndEndBeforeStart()
    {
        var tmc = await GetProjectAsync("TMC");
        var retainer = await GetResourceByNameAsync("External Design Retainer");
        var cut = Render<ResourcesTab>(p => p.Add(x => x.ProjectId, tmc.Id));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=allocate-resource-btn]")));

        cut.Find("[data-testid=allocate-resource-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Allocate resource")));

        cut.Find("#ra-res").Change(retainer.Id.ToString());
        cut.Find("#ra-amt").Change("0");
        FindDialog(cut, "Allocate resource").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Amount must be greater than zero.", cut.Find("[data-testid=alloc-form-errors]").TextContent));

        cut.Find("#ra-amt").Change("5");
        cut.Find("#ra-s").Change("2026-12-20");
        cut.Find("#ra-e").Change("2026-12-05");
        FindDialog(cut, "Allocate resource").QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
            Assert.False(string.IsNullOrWhiteSpace(cut.Find("[data-testid=alloc-form-errors]").TextContent)));
    }

    [Fact]
    public async Task ResourcesTab_ToolbarNewResourceAndValidation_OverAllocatedWarning_ConfirmCancel_Refresh_AndEmptyState()
    {
        var tmc = await GetProjectAsync("TMC");
        var cp2 = await GetProjectAsync("CP2");
        var runnerPool = await GetResourceByNameAsync("CI Build Runner Pool");
        var retainer = await GetResourceByNameAsync("External Design Retainer");
        var existingAlloc = (await ResourceService.GetProjectAllocationsAsync(tmc.Id)).First();

        // Push CI Build Runner Pool over capacity (4 + 6 = 10 > 8)
        await ResourceService.AllocateResourceAsync(cp2.Id, new SaveResourceAllocationRequest(runnerPool.Id, 6m));

        var cut = Render<ResourcesTab>(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 0));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=new-resource-btn]")));

        // 1. Toolbar + New Resource validation -> [data-testid=resource-form-errors], then valid create
        cut.Find("[data-testid=new-resource-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "New Resource")));
        var resModal = FindDialog(cut, "New Resource");
        resModal.QuerySelector("#res-name")!.Change("   ");
        resModal.QuerySelector("#res-unit")!.Change("   ");
        resModal.QuerySelector("#res-cap")!.Change("-2");
        resModal.QuerySelector("#res-cost")!.Change("-1");
        resModal.QuerySelector(".modal-footer button.btn-primary")!.Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=resource-form-errors]").TextContent;
            Assert.Contains("Resource name is required.", err);
            Assert.Contains("Unit is required.", err);
            Assert.Contains("Capacity cannot be negative.", err);
            Assert.Contains("Cost per unit cannot be negative.", err);
        });

        resModal = FindDialog(cut, "New Resource");
        resModal.QuerySelector("#res-name")!.Change("Toolbar QA Lab");
        resModal.QuerySelector("#res-unit")!.Change("racks");
        resModal.QuerySelector("#res-cap")!.Change("3");
        resModal.QuerySelector("#res-cost")!.Change("100");
        resModal.QuerySelector(".modal-footer button.btn-primary")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[aria-label='New Resource']")));
        Assert.Equal("Toolbar QA Lab", (await GetResourceByNameAsync("Toolbar QA Lab")).Name);

        // 2. Over-allocated warning banner in Allocate modal
        cut.Find("[data-testid=allocate-resource-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Allocate resource")));
        cut.Find("#ra-res").Change(runnerPool.Id.ToString());
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("over-allocated", FindDialog(cut, "Allocate resource").QuerySelector(".alert-banner.alert-warning")!.TextContent, StringComparison.OrdinalIgnoreCase));
        FindDialog(cut, "Allocate resource").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // 3. ConfirmDialog Cancel on Delete Allocation & Delete Resource
        cut.Find($"[data-testid='delete-alloc-{existingAlloc.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Allocation")));
        cut.Find("[data-testid=cancel-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[role='dialog']")));
        Assert.Contains(await ResourceService.GetProjectAllocationsAsync(tmc.Id), a => a.Id == existingAlloc.Id);

        cut.Find("[data-testid=manage-resources-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll($"[data-testid='delete-resource-{retainer.Id}']")));
        cut.Find($"[data-testid='delete-resource-{retainer.Id}']").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotNull(FindDialog(cut, "Delete Resource")));
        FindDialog(cut, "Delete Resource").QuerySelector("[data-testid=cancel-btn]")!.Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[aria-label='Delete Resource']")));
        Assert.Equal(retainer.Id, (await GetResourceByNameAsync("External Design Retainer")).Id);
        FindDialog(cut, "Manage Resources").QuerySelector(".modal-footer button.btn-secondary")!.Click();

        // 4. RefreshToken reload picks up new external allocation
        await ResourceService.AllocateResourceAsync(tmc.Id, new SaveResourceAllocationRequest(retainer.Id, 4m));
        cut.Render(p => p
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.RefreshToken, 1));
        await WaitForAssertionAsync(cut, () => Assert.Contains("External Design Retainer", cut.Markup));

        // 5. Empty allocations state on fresh project
        var wf = await GetWorkflowByNameAsync("Software Delivery");
        var emptyProj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("No Resources", "NRS", wf.Id));
        var emptyCut = Render<ResourcesTab>(p => p.Add(x => x.ProjectId, emptyProj.Id));
        await WaitForAssertionAsync(emptyCut, () => Assert.Contains("No allocations", emptyCut.Find("[data-testid=empty-state]").TextContent));
    }

    // --- F10: WorkflowTab & WorkflowEditor ---

    [Fact]
    public async Task WorkflowTab_ReadOnly_RendersSharedWarningStagesCategoryTonesAndTransitions()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<WorkflowTab>(p => p
            .Add(x => x.WorkflowId, tmc.WorkflowId)
            .Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.NotEmpty(cut.FindAll("[data-testid=shared-workflow-warning]"));
            Assert.NotEmpty(cut.FindAll("[data-testid=clone-assign-workflow-btn]"));
            Assert.Contains("Allowed transitions (8)", cut.Markup);
            Assert.Contains("In Progress (WIP 3)", cut.Markup);
            Assert.Contains("Todo", cut.Markup);
            Assert.Contains("InProgress", cut.Markup);
            Assert.Contains("Done", cut.Markup);
        });
    }

    [Fact]
    public async Task WorkflowTab_InlineEditor_AddUpdateRemoveStageAndToggleTransition_Persists()
    {
        var tmc = await GetProjectAsync("TMC");
        var changed = 0;

        var cut = Render<WorkflowTab>(p => p
            .Add(x => x.WorkflowId, tmc.WorkflowId)
            .Add(x => x.ProjectId, tmc.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=edit-workflow-btn]")));

        cut.Find("[data-testid=edit-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=workflow-editor]")));

        cut.Find("[data-testid=add-stage-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Equal(6, cut.FindAll("[data-testid=stage-row]").Count));

        cut.FindAll("[data-testid=stage-row]")[^1].QuerySelector("input[aria-label='Stage name']")!.Change("QA Gate");
        cut.FindAll("[data-testid=stage-row]")[^1].QuerySelector("select[aria-label='Stage category']")!.Change(StageCategory.InProgress.ToString());
        cut.FindAll("[data-testid=stage-row]")[^1].QuerySelector("input[type='number'][aria-label='WIP limit']")!.Change("2");

        cut.Find("input[aria-label='Allow transition from Review to QA Gate']").Change(true);
        cut.Find("[data-testid=save-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=workflow-editor]"));
            Assert.Contains("QA Gate (WIP 2)", cut.Markup);
            Assert.Contains("Allowed transitions (9)", cut.Markup);
            Assert.True(changed >= 1);
        });

        var persisted = await WorkflowService.GetWorkflowByIdAsync(tmc.WorkflowId);
        Assert.Contains(persisted!.Stages, s => s.Name == "QA Gate" && s.WipLimit == 2);

        // Remove the newly added stage cleanly
        cut.Find("[data-testid=edit-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Equal(6, cut.FindAll("[data-testid=stage-row]").Count));

        cut.FindAll("[data-testid=remove-stage-btn]")[^1].Click();
        cut.Find("[data-testid=save-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=workflow-editor]"));
            Assert.DoesNotContain("QA Gate", cut.Markup);
        });
    }

    [Fact]
    public async Task WorkflowTab_CloneAndAssignOnEmptyProject_SucceedsAndUpdatesProjectWorkflow()
    {
        var sharedWf = await GetWorkflowByNameAsync("Software Delivery");
        var emptyProj = await ProjectService.CreateProjectAsync(new CreateProjectRequest("Empty Workflow Project", "EWF", sharedWf.Id));
        var changed = 0;

        var cut = Render<WorkflowTab>(p => p
            .Add(x => x.WorkflowId, sharedWf.Id)
            .Add(x => x.ProjectId, emptyProj.Id)
            .Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=clone-assign-workflow-btn]")));

        cut.Find("[data-testid=clone-assign-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=shared-workflow-warning]"));
            Assert.Contains("Software Delivery (EWF)", cut.Markup);
            Assert.True(changed >= 1);
        });

        var updatedProject = await ProjectService.GetProjectByIdAsync(emptyProj.Id);
        Assert.NotEqual(sharedWf.Id, updatedProject!.WorkflowId);
        Assert.Equal("Software Delivery (EWF)", updatedProject.WorkflowName);
    }

    [Fact]
    public async Task WorkflowTab_CloneAndAssignOnProjectWithTasks_ShowsErrorAndCleansUpClone()
    {
        var tmc = await GetProjectAsync("TMC");
        var beforeCount = (await WorkflowService.GetWorkflowsAsync()).Count;

        var cut = Render<WorkflowTab>(p => p
            .Add(x => x.WorkflowId, tmc.WorkflowId)
            .Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=clone-assign-workflow-btn]")));

        cut.Find("[data-testid=clone-assign-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=workflow-clone-error]").TextContent;
            Assert.Contains("while it still has tasks", err, StringComparison.OrdinalIgnoreCase);
        });

        var afterProject = await ProjectService.GetProjectByIdAsync(tmc.Id);
        Assert.Equal(tmc.WorkflowId, afterProject!.WorkflowId);
        Assert.Equal(beforeCount, (await WorkflowService.GetWorkflowsAsync()).Count);
    }

    [Fact]
    public async Task WorkflowTab_InlineEditor_RemoveStageWithTasks_ShowsEditorError()
    {
        var tmc = await GetProjectAsync("TMC");
        var cut = Render<WorkflowTab>(p => p
            .Add(x => x.WorkflowId, tmc.WorkflowId)
            .Add(x => x.ProjectId, tmc.Id));

        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=edit-workflow-btn]")));
        cut.Find("[data-testid=edit-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.Equal(5, cut.FindAll("[data-testid=stage-row]").Count));

        // Remove "To Do" (index 1, which has tasks)
        cut.FindAll("[data-testid=remove-stage-btn]")[1].Click();
        cut.Find("[data-testid=save-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () =>
        {
            var err = cut.Find("[data-testid=workflow-editor-errors]").TextContent;
            Assert.Contains("still has tasks", err, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task WorkflowTab_ZeroTransitions_ShowsNoTransitionsEmptyState()
    {
        var customWf = await WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Simple Two-Stage",
            "No transitions",
            IsTemplate: false,
            Stages:
            [
                new SaveWorkflowStageRequest(null, "Open", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Closed", StageCategory.Done, "#a3e635", 1, null)
            ],
            Transitions: []));

        var cut = Render<WorkflowTab>(p => p.Add(x => x.WorkflowId, customWf.Id));

        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Contains("Allowed transitions (0)", cut.Markup);
            Assert.Contains("No transitions configured", cut.Find("[data-testid=empty-state]").TextContent);
        });
    }

    [Fact]
    public async Task WorkflowTab_ValidationReorderCancelRefreshToken_AndWorkflowNotFound_WorkCleanly()
    {
        // 1. Guid.Empty -> "Workflow not found"
        var notFoundCut = Render<WorkflowTab>(p => p.Add(x => x.WorkflowId, Guid.Empty));
        await WaitForAssertionAsync(notFoundCut, () =>
            Assert.Contains("Workflow not found", notFoundCut.Find("[data-testid=empty-state]").TextContent));

        // 2. Create fresh workflow to test validation, reorder, Cancel, and RefreshToken
        var customWf = await WorkflowService.CreateWorkflowAsync(new SaveWorkflowRequest(
            "Custom Flow",
            "Editable",
            IsTemplate: false,
            Stages:
            [
                new SaveWorkflowStageRequest(null, "First", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(null, "Second", StageCategory.Done, "#a3e635", 1, null)
            ],
            Transitions: []));

        var cut = Render<WorkflowTab>(p => p
            .Add(x => x.WorkflowId, customWf.Id)
            .Add(x => x.RefreshToken, 0));
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("[data-testid=edit-workflow-btn]")));

        // Cancel discards unsaved edits
        cut.Find("[data-testid=edit-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#wf-name")));
        cut.Find("#wf-name").Change("Discarded Flow Name");
        cut.Find("[data-testid=add-stage-btn]").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Cancel").Click();
        await WaitForAssertionAsync(cut, () =>
        {
            Assert.Empty(cut.FindAll("[data-testid=workflow-editor]"));
            Assert.DoesNotContain("Discarded Flow Name", cut.Markup);
            Assert.Contains("Custom Flow", cut.Markup);
        });

        // Validation: blank name, blank stage name, duplicate stage name, 0 stages
        cut.Find("[data-testid=edit-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.NotEmpty(cut.FindAll("#wf-name")));

        cut.Find("#wf-name").Change("   ");
        cut.Find("[data-testid=save-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Workflow name is required.", cut.Find("[data-testid=workflow-editor-errors]").TextContent));

        cut.Find("#wf-name").Change("Custom Flow");
        cut.FindAll("[data-testid=stage-row]")[0].QuerySelector("input[aria-label='Stage name']")!.Change("   ");
        cut.Find("[data-testid=save-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("Every stage must have a name.", cut.Find("[data-testid=workflow-editor-errors]").TextContent));

        cut.FindAll("[data-testid=stage-row]")[0].QuerySelector("input[aria-label='Stage name']")!.Change("Second");
        cut.Find("[data-testid=save-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("duplicate", cut.Find("[data-testid=workflow-editor-errors]").TextContent, StringComparison.OrdinalIgnoreCase));

        cut.FindAll("[data-testid=stage-row]")[0].QuerySelector("input[aria-label='Stage name']")!.Change("First");

        // Reorder stages: Move Second up (index 1 -> 0), then Move First up? Wait: Second up puts Second at 0, First at 1.
        // Then Move down on index 0 puts First back at 0, Second at 1; or verify Second at 0 after Save!
        cut.FindAll("button[title='Move up']")[1].Click();
        cut.Find("[data-testid=save-workflow-btn]").Click();

        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=workflow-editor]")));
        var reordered = await WorkflowService.GetWorkflowByIdAsync(customWf.Id);
        Assert.Equal("Second", reordered!.Stages.OrderBy(s => s.Order).First().Name);
        Assert.Equal("First", reordered.Stages.OrderBy(s => s.Order).Last().Name);

        // Move down on index 0 restores First -> Second
        cut.Find("[data-testid=edit-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Equal(2, cut.FindAll("[data-testid=stage-row]").Count));
        cut.FindAll("button[title='Move down']")[0].Click();
        cut.Find("[data-testid=save-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Empty(cut.FindAll("[data-testid=workflow-editor]")));
        var restored = await WorkflowService.GetWorkflowByIdAsync(customWf.Id);
        Assert.Equal("First", restored!.Stages.OrderBy(s => s.Order).First().Name);

        // 0 stages validation
        cut.Find("[data-testid=edit-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () => Assert.Equal(2, cut.FindAll("[data-testid=stage-row]").Count));
        cut.FindAll("[data-testid=remove-stage-btn]")[0].Click();
        cut.FindAll("[data-testid=remove-stage-btn]")[0].Click();
        cut.Find("[data-testid=save-workflow-btn]").Click();
        await WaitForAssertionAsync(cut, () =>
            Assert.Contains("At least one stage is required.", cut.Find("[data-testid=workflow-editor-errors]").TextContent));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Cancel").Click();

        // RefreshToken reload
        await WorkflowService.UpdateWorkflowAsync(customWf.Id, new SaveWorkflowRequest(
            "Custom Flow Refreshed",
            "Editable",
            false,
            [
                new SaveWorkflowStageRequest(restored.Stages[0].Id, "First", StageCategory.Todo, "#22d3ee", 0, null),
                new SaveWorkflowStageRequest(restored.Stages[1].Id, "Second", StageCategory.Done, "#a3e635", 1, null)
            ],
            []));
        cut.Render(p => p
            .Add(x => x.WorkflowId, customWf.Id)
            .Add(x => x.RefreshToken, 1));
        await WaitForAssertionAsync(cut, () => Assert.Contains("Custom Flow Refreshed", cut.Markup));
    }
}
