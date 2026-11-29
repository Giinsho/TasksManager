using Microsoft.EntityFrameworkCore;
using TasksManager.Domain.Entities;
using TasksManager.Domain.Enums;

namespace TasksManager.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, TimeProvider? timeProvider = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        if (await db.Workflows.AnyAsync(ct))
        {
            return;
        }

        var utcNow = (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime;

        // 1. Workflows & Stages & Transitions
        var softwareWorkflow = new Workflow(
            "Software Delivery",
            "Standard Kanban delivery workflow with WIP limits and review gates.",
            isTemplate: true,
            utcNow: utcNow);

        var swBacklog = new WorkflowStage(softwareWorkflow.Id, "Backlog", StageCategory.Todo, 0, "#9aa0ab");
        var swTodo = new WorkflowStage(softwareWorkflow.Id, "To Do", StageCategory.Todo, 1, "#22d3ee", wipLimit: 6);
        var swInProgress = new WorkflowStage(softwareWorkflow.Id, "In Progress", StageCategory.InProgress, 2, "#8b5cf6", wipLimit: 3);
        var swReview = new WorkflowStage(softwareWorkflow.Id, "Review", StageCategory.InProgress, 3, "#fbbf24", wipLimit: 2);
        var swDone = new WorkflowStage(softwareWorkflow.Id, "Done", StageCategory.Done, 4, "#a3e635");

        softwareWorkflow.Stages.Add(swBacklog);
        softwareWorkflow.Stages.Add(swTodo);
        softwareWorkflow.Stages.Add(swInProgress);
        softwareWorkflow.Stages.Add(swReview);
        softwareWorkflow.Stages.Add(swDone);

        softwareWorkflow.AddTransition(swBacklog, swTodo, "Schedule");
        softwareWorkflow.AddTransition(swTodo, swBacklog, "Defer");
        softwareWorkflow.AddTransition(swTodo, swInProgress, "Start Work");
        softwareWorkflow.AddTransition(swInProgress, swTodo, "Pause");
        softwareWorkflow.AddTransition(swInProgress, swReview, "Request Review");
        softwareWorkflow.AddTransition(swReview, swInProgress, "Request Changes");
        softwareWorkflow.AddTransition(swReview, swDone, "Approve");
        softwareWorkflow.AddTransition(swDone, swInProgress, "Reopen");

        var triageWorkflow = new Workflow(
            "Bug Triage",
            "Focused incident triage and verification flow.",
            isTemplate: true,
            utcNow: utcNow);

        var trReported = new WorkflowStage(triageWorkflow.Id, "Reported", StageCategory.Todo, 0, "#f472b6");
        var trInvestigating = new WorkflowStage(triageWorkflow.Id, "Investigating", StageCategory.InProgress, 1, "#fbbf24", wipLimit: 4);
        var trFixing = new WorkflowStage(triageWorkflow.Id, "Fixing", StageCategory.InProgress, 2, "#8b5cf6", wipLimit: 3);
        var trVerified = new WorkflowStage(triageWorkflow.Id, "Verified", StageCategory.Done, 3, "#a3e635");

        triageWorkflow.Stages.Add(trReported);
        triageWorkflow.Stages.Add(trInvestigating);
        triageWorkflow.Stages.Add(trFixing);
        triageWorkflow.Stages.Add(trVerified);

        triageWorkflow.AddTransition(trReported, trInvestigating, "Triage");
        triageWorkflow.AddTransition(trInvestigating, trFixing, "Confirm Root Cause");
        triageWorkflow.AddTransition(trFixing, trInvestigating, "Re-investigate");
        triageWorkflow.AddTransition(trFixing, trVerified, "Verify Fix");
        triageWorkflow.AddTransition(trVerified, trInvestigating, "Regressed");

        db.Workflows.AddRange(softwareWorkflow, triageWorkflow);

        // 2. Roles
        var roleLead = new Role("Tech Lead", "#8b5cf6", "Architecture, reviews, and technical guidance.");
        var roleBackend = new Role("Backend Engineer", "#22d3ee", "Domain, persistence, and API services.");
        var roleFrontend = new Role("Frontend Engineer", "#f472b6", "Blazor UI, styling, and interactive UX.");
        var roleQa = new Role("QA Engineer", "#a3e635", "Automated tests, exploratory QA, and quality gates.");
        var rolePm = new Role("Product Manager", "#fbbf24", "Roadmap, scope, and milestone coordination.");
        db.Roles.AddRange(roleLead, roleBackend, roleFrontend, roleQa, rolePm);

        // 3. People (Elena intentionally over-allocated > 100% across active projects)
        var elena = new Person("Elena Vance", "elena.vance@tasksmanager.local", "Staff Engineer", "#8b5cf6", 40m, true, null, utcNow);
        var marcus = new Person("Marcus Chen", "marcus.chen@tasksmanager.local", "Backend Developer", "#22d3ee", 40m, true, null, utcNow);
        var priya = new Person("Priya Nair", "priya.nair@tasksmanager.local", "UI Engineer", "#f472b6", 40m, true, null, utcNow);
        var lucas = new Person("Lucas Meyer", "lucas.meyer@tasksmanager.local", "QA Lead", "#a3e635", 36m, true, null, utcNow);
        var hannah = new Person("Hannah Brooks", "hannah.brooks@tasksmanager.local", "Product Owner", "#fbbf24", 40m, true, null, utcNow);
        db.People.AddRange(elena, marcus, priya, lucas, hannah);

        // 4. Projects
        var projCore = new Project(
            "TasksManager Core",
            "TMC",
            softwareWorkflow.Id,
            "Core Asana-like workspace platform with Kanban boards, timelines, and quality tracking.",
            ProjectStatus.Active,
            utcNow.AddDays(-21),
            utcNow.AddDays(30),
            "#8b5cf6",
            utcNow);

        var projPortal = new Project(
            "Client Portal v2",
            "CP2",
            softwareWorkflow.Id,
            "External stakeholder portal with real-time reporting and resource dashboards.",
            ProjectStatus.Planning,
            utcNow.AddDays(5),
            utcNow.AddDays(60),
            "#22d3ee",
            utcNow);

        var projLegacy = new Project(
            "Legacy Triage",
            "LEG",
            triageWorkflow.Id,
            "Completed stabilization sprint for legacy service retirement.",
            ProjectStatus.Completed,
            utcNow.AddDays(-60),
            utcNow.AddDays(-5),
            "#a3e635",
            utcNow);

        db.Projects.AddRange(projCore, projPortal, projLegacy);

        // 5. Project Members (including historical LeftAt member and >100% allocation for Elena)
        db.ProjectMembers.AddRange(
            ProjectMember.Join(projCore.Id, elena.Id, roleLead.Id, utcNow.AddDays(-21), 65),
            ProjectMember.Join(projCore.Id, marcus.Id, roleBackend.Id, utcNow.AddDays(-20), 80),
            ProjectMember.Join(projCore.Id, priya.Id, roleFrontend.Id, utcNow.AddDays(-18), 75),
            ProjectMember.Join(projCore.Id, lucas.Id, roleQa.Id, utcNow.AddDays(-15), 50),
            ProjectMember.Join(projCore.Id, hannah.Id, rolePm.Id, utcNow.AddDays(-21), 40, utcNow.AddDays(-3)),
            ProjectMember.Join(projPortal.Id, elena.Id, roleLead.Id, utcNow.AddDays(-2), 55),
            ProjectMember.Join(projPortal.Id, hannah.Id, rolePm.Id, utcNow.AddDays(-2), 60),
            ProjectMember.Join(projLegacy.Id, marcus.Id, roleBackend.Id, utcNow.AddDays(-60), 50)
        );

        // 6. Milestones
        var msAlpha = new Milestone(projCore.Id, "M1 Domain Foundation", "Complete entities, rules, and domain tests.", utcNow.AddDays(-7), isCompleted: true, utcNow);
        var msBeta = new Milestone(projCore.Id, "M2 Core Workspace Beta", "Kanban board, task drawer, and audit logging.", utcNow.AddDays(14), isCompleted: false, utcNow);
        var msPortalKickoff = new Milestone(projPortal.Id, "Discovery & Architecture", "Finalize wireframes and integration contracts.", utcNow.AddDays(20), isCompleted: false, utcNow);
        db.Milestones.AddRange(msAlpha, msBeta, msPortalKickoff);

        // 7. Tasks (with subtasks, overdue, Done, dependencies, time entries, comments)
        var t1 = new TaskItem(
            projCore.Id,
            "Design Domain Entity Model",
            swDone,
            0,
            TaskPriority.High,
            "Establish zero-dependency Domain layer with invariants.",
            elena.Id,
            12m,
            utcNow.AddDays(-20),
            utcNow.AddDays(-10),
            null,
            msAlpha.Id,
            "domain,architecture",
            0,
            utcNow.AddDays(-20));

        var t2 = new TaskItem(
            projCore.Id,
            "Implement EF Core AuditInterceptor",
            swReview,
            0,
            TaskPriority.Critical,
            "Capture JSON diffs on Create/Update/Delete without empty diffs.",
            marcus.Id,
            10m,
            utcNow.AddDays(-8),
            utcNow.AddDays(-1), // Overdue!
            null,
            msBeta.Id,
            "efcore,audit",
            0,
            utcNow.AddDays(-8));

        var t3 = new TaskItem(
            projCore.Id,
            "Build Kanban Drag-and-Drop Board",
            swInProgress,
            0,
            TaskPriority.High,
            "HTML5 drag-and-drop columns with WIP limit badges.",
            priya.Id,
            16m,
            utcNow.AddDays(-5),
            utcNow.AddDays(4),
            null,
            msBeta.Id,
            "blazor,ui",
            0,
            utcNow.AddDays(-5));

        var t4 = new TaskItem(
            projCore.Id,
            "Add WIP Limit Visual Indicator",
            swInProgress,
            1,
            TaskPriority.Medium,
            "Highlight columns at or exceeding WIP limit.",
            priya.Id,
            4m,
            utcNow.AddDays(-3),
            utcNow.AddDays(3),
            t3.Id,
            msBeta.Id,
            "blazor,kanban",
            1,
            utcNow.AddDays(-3));

        var t5 = new TaskItem(
            projCore.Id,
            "Write Workflow JSON Round-Trip Tests",
            swTodo,
            0,
            TaskPriority.Medium,
            "Verify export/import schema v1 and negative validation cases.",
            lucas.Id,
            6m,
            utcNow.AddDays(-4),
            utcNow.AddDays(-2), // Overdue!
            null,
            msBeta.Id,
            "testing,workflows",
            0,
            utcNow.AddDays(-4));

        var t6 = new TaskItem(
            projCore.Id,
            "Implement Timeline Gantt View",
            swTodo,
            1,
            TaskPriority.Low,
            "Read-only CSS Gantt bars with unscheduled bucket.",
            elena.Id,
            8m,
            utcNow.AddDays(2),
            utcNow.AddDays(12),
            null,
            msBeta.Id,
            "timeline,css",
            1,
            utcNow.AddDays(-2));

        var t7 = new TaskItem(
            projCore.Id,
            "Docker Compose Production Hardening",
            swBacklog,
            0,
            TaskPriority.Low,
            "Verify SQLite volume permissions and healthchecks.",
            marcus.Id,
            5m,
            null,
            null,
            null,
            null,
            "docker,ops",
            0,
            utcNow.AddDays(-1));

        var t8 = new TaskItem(
            projCore.Id,
            "Subtask: Keyboard Accessibility for Cards",
            swTodo,
            2,
            TaskPriority.Low,
            "Ensure task cards support keyboard focus and Enter.",
            priya.Id,
            3m,
            utcNow.AddDays(1),
            utcNow.AddDays(5),
            t3.Id,
            msBeta.Id,
            "a11y",
            2,
            utcNow.AddDays(-1));

        var t9 = new TaskItem(
            projPortal.Id,
            "Define Stakeholder Role Matrix",
            swInProgress,
            0,
            TaskPriority.High,
            "Map external viewer permissions for v2 portal.",
            elena.Id,
            6m,
            utcNow.AddDays(5),
            utcNow.AddDays(14),
            null,
            msPortalKickoff.Id,
            "security,portal",
            0,
            utcNow);

        var t10 = new TaskItem(
            projPortal.Id,
            "Draft Portal Design Tokens",
            swBacklog,
            0,
            TaskPriority.Medium,
            "Align dark theme tokens with core TasksManager palette.",
            priya.Id,
            4m,
            utcNow.AddDays(7),
            utcNow.AddDays(16),
            null,
            msPortalKickoff.Id,
            "design",
            0,
            utcNow);

        var t11 = new TaskItem(
            projLegacy.Id,
            "Decommission Legacy Cron Runner",
            trVerified,
            0,
            TaskPriority.Medium,
            "Archive legacy job runner after migration.",
            marcus.Id,
            4m,
            utcNow.AddDays(-40),
            utcNow.AddDays(-25),
            null,
            null,
            "cleanup",
            0,
            utcNow.AddDays(-40));

        var t12 = new TaskItem(
            projCore.Id,
            "Add Global Search Indexing Polish",
            swBacklog,
            1,
            TaskPriority.Medium,
            "Ensure TopBar search matches projects, tasks, people, and issues.",
            hannah.Id,
            3m,
            null,
            utcNow.AddDays(9),
            null,
            msBeta.Id,
            "search",
            1,
            utcNow);

        db.TaskItems.AddRange(t1, t2, t3, t4, t5, t6, t7, t8, t9, t10, t11, t12);

        // Dependencies (t3 depends on t1; t6 depends on t3)
        db.TaskDependencies.AddRange(
            new TaskDependency(t3.Id, t1.Id, utcNow.AddDays(-5)),
            new TaskDependency(t6.Id, t3.Id, utcNow.AddDays(-2))
        );

        // Time Entries
        db.TimeEntries.AddRange(
            new TimeEntry(t1.Id, 11.5m, utcNow.AddDays(-12), elena.Id, "Initial entity graph modeling", utcNow.AddDays(-12)),
            new TimeEntry(t2.Id, 4.5m, utcNow.AddDays(-4), marcus.Id, "Implemented SaveChangesInterceptor sync/async", utcNow.AddDays(-4)),
            new TimeEntry(t2.Id, 2.0m, utcNow.AddDays(-2), marcus.Id, "Added indirect TaskItem ProjectId lookup", utcNow.AddDays(-2)),
            new TimeEntry(t3.Id, 6.0m, utcNow.AddDays(-2), priya.Id, "Board column layout and card states", utcNow.AddDays(-2)),
            new TimeEntry(t4.Id, 1.5m, utcNow.AddDays(-1), priya.Id, "WIP badge amber/red styling", utcNow.AddDays(-1)),
            new TimeEntry(t11.Id, 3.5m, utcNow.AddDays(-28), marcus.Id, "Final legacy shutdown", utcNow.AddDays(-28))
        );

        // Comments
        db.Comments.AddRange(
            new Comment(t2.Id, "Make sure empty updates that only touch UpdatedAt do not emit ChangeLog rows.", elena.Id, utcNow.AddDays(-3)),
            new Comment(t2.Id, "Confirmed! Added OriginalValue vs CurrentValue comparison excluding UpdatedAt.", marcus.Id, utcNow.AddDays(-2)),
            new Comment(t3.Id, "WIP badges should turn amber at limit and red if ever exceeded.", priya.Id, utcNow.AddDays(-2)),
            new Comment(t5.Id, "Covering dangling stage transitions and schemaVersion != 1 in tests.", lucas.Id, utcNow.AddDays(-1))
        );

        // 8. Resources & Allocations
        var resBuildAgent = new Resource("CI Build Runner Pool", ResourceType.Equipment, 8m, "runners", 120m, "Dedicated Linux build agents.");
        var resCloudBudget = new Resource("Q4 Cloud Infrastructure", ResourceType.Budget, 5000m, "USD", 1m, "Hosting and managed storage budget.");
        var resIdeLicenses = new Resource("JetBrains Team Licenses", ResourceType.License, 10m, "seats", 25m, "Developer tooling seats.");
        var resDesignHours = new Resource("External Design Retainer", ResourceType.PersonHours, 80m, "hours", 110m, "UX review consulting.");
        db.Resources.AddRange(resBuildAgent, resCloudBudget, resIdeLicenses, resDesignHours);

        db.ResourceAllocations.AddRange(
            new ResourceAllocation(projCore.Id, resBuildAgent.Id, 4m, utcNow.AddDays(-21), utcNow.AddDays(30), "Primary CI pipeline"),
            new ResourceAllocation(projCore.Id, resCloudBudget.Id, 2200m, utcNow.AddDays(-21), utcNow.AddDays(30), "Staging + prod containers"),
            new ResourceAllocation(projPortal.Id, resCloudBudget.Id, 1500m, utcNow.AddDays(5), utcNow.AddDays(60), "Portal preview environment"),
            new ResourceAllocation(projCore.Id, resIdeLicenses.Id, 5m, null, null, "Core team seats")
        );

        // 9. Repository Links
        db.RepositoryLinks.AddRange(
            new RepositoryLink(projCore.Id, "https://github.com/acme/tasks-manager", RepositoryProvider.GitHub, "main", "Monorepo for Domain, Application, Infrastructure, and Blazor Web."),
            new RepositoryLink(projCore.Id, "https://gitlab.com/acme/tasks-infra-deploy", RepositoryProvider.GitLab, "production", "Container deployment manifests."),
            new RepositoryLink(projPortal.Id, "https://github.com/acme/client-portal-v2", RepositoryProvider.GitHub, "develop", "Client portal frontend repository.")
        );

        // 10. Project Notes
        db.ProjectNotes.AddRange(
            new ProjectNote(
                projCore.Id,
                "Architecture Decisions",
                "# Architecture Decisions\n\n- **Persistence**: `IDbContextFactory<AppDbContext>` per operation for Blazor Server concurrency safety.\n- **Dates**: All timestamps stored in UTC `DateTime`.\n- **Audit**: `SaveChangesInterceptor` records camelCase JSON diffs.",
                utcNow.AddDays(-15)),
            new ProjectNote(
                projCore.Id,
                "Release Checklist",
                "## M2 Gate Checklist\n\n- Run `dotnet build TasksManager.sln -warnaserror`\n- Run `dotnet test TasksManager.sln`\n- Verify `InitialCreate` migration applies cleanly",
                utcNow.AddDays(-3)),
            new ProjectNote(
                projPortal.Id,
                "Kickoff Summary",
                "## Kickoff Notes\n\nInitial stakeholder alignment complete. Targeting Q1 pilot.",
                utcNow)
        );

        // 11. Test Cases
        db.TestCases.AddRange(
            new TestCase(projCore.Id, "Task stage move enforces transitions", "TaskItem.MoveToStage", TestCaseStatus.Passing, t1.Id, "Covered by Domain.Tests", utcNow.AddDays(-5)),
            new TestCase(projCore.Id, "AuditInterceptor logs JSON diffs on update", "AuditInterceptor", TestCaseStatus.Written, t2.Id, "Verify no empty diffs", utcNow.AddDays(-2)),
            new TestCase(projCore.Id, "Kanban WIP badge blocks over-limit move", "ProjectBoard.razor", TestCaseStatus.ToWrite, t3.Id, "M5 bUnit test", utcNow.AddDays(-1)),
            new TestCase(projCore.Id, "Workflow JSON rejects dangling transition", "WorkflowJsonSerializer", TestCaseStatus.Failing, t5.Id, "Needs invalid-enum check", utcNow.AddDays(-1)),
            new TestCase(projLegacy.Id, "Legacy cron shutdown smoke check", "LegacyCron", TestCaseStatus.Skipped, t11.Id, "Decommissioned", utcNow.AddDays(-25))
        );

        // 12. Issue Entries
        db.IssueEntries.AddRange(
            new IssueEntry(projCore.Id, IssueSeverity.Error, "SQLite decimal SUM NotSupportedException on aggregate query", "EF Core SQLite cannot translate Sum(decimal) directly in SQL.", "AppReadStore", t2.Id, IssueStatus.Open, utcNow.AddDays(-2)),
            new IssueEntry(projCore.Id, IssueSeverity.Warning, "Review column approaching WIP limit", "Review stage currently holds 1 of 2 allowed tasks.", "KanbanBoard", t2.Id, IssueStatus.Acknowledged, utcNow.AddDays(-1)),
            new IssueEntry(projCore.Id, IssueSeverity.Critical, "Workflow import must reject self-loop transitions", "Self-loops break Kanban transition assumptions.", "WorkflowValidator", t5.Id, IssueStatus.Open, utcNow.AddDays(-1)),
            new IssueEntry(projCore.Id, IssueSeverity.Info, "Seed demo data initialized", "Initial demo dataset verified on SQLite.", "DbSeeder", null, IssueStatus.Resolved, utcNow.AddDays(-10)),
            new IssueEntry(projPortal.Id, IssueSeverity.Warning, "Elena Vance overallocated across active projects", "Combined allocation exceeds 100% across TMC and CP2.", "WorkloadMonitor", t9.Id, IssueStatus.Open, utcNow)
        );

        await db.SaveChangesAsync(ct);
    }
}
