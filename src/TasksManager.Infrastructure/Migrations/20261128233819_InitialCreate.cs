using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TasksManager.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261128233819_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ChangeLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EntityType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                EntityId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                ProjectId = table.Column<Guid>(type: "TEXT", nullable: true),
                Action = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                FieldDiffJson = table.Column<string>(type: "TEXT", nullable: false),
                Timestamp = table.Column<DateTime>(type: "TEXT", nullable: false),
                ActorName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                ActorId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChangeLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "People",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                FullName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Email = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                Title = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                AvatarColor = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                CapacityHoursPerWeek = table.Column<decimal>(type: "TEXT", precision: 8, scale: 2, nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                IdentityUserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_People", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Resources",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Type = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Capacity = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                Unit = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                CostPerUnit = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Resources", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Roles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                Color = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Roles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Workflows",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                IsTemplate = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Workflows", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Projects",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                Key = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                StartDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                Color = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                WorkflowId = table.Column<Guid>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Projects", x => x.Id);
                table.ForeignKey(
                    name: "FK_Projects_Workflows_WorkflowId",
                    column: x => x.WorkflowId,
                    principalTable: "Workflows",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WorkflowStages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                WorkflowId = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                Category = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Color = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                Order = table.Column<int>(type: "INTEGER", nullable: false),
                WipLimit = table.Column<int>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkflowStages", x => x.Id);
                table.UniqueConstraint("AK_WorkflowStages_WorkflowId_Id", x => new { x.WorkflowId, x.Id });
                table.ForeignKey(
                    name: "FK_WorkflowStages_Workflows_WorkflowId",
                    column: x => x.WorkflowId,
                    principalTable: "Workflows",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Milestones",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                IsCompleted = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Milestones", x => x.Id);
                table.ForeignKey(
                    name: "FK_Milestones_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProjectMembers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                PersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                RoleId = table.Column<Guid>(type: "TEXT", nullable: false),
                JoinedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                LeftAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                AllocationPercent = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectMembers", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProjectMembers_People_PersonId",
                    column: x => x.PersonId,
                    principalTable: "People",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProjectMembers_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProjectMembers_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProjectNotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Body = table.Column<string>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectNotes", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProjectNotes_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RepositoryLinks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                Url = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                Provider = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                DefaultBranch = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RepositoryLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_RepositoryLinks_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ResourceAllocations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                ResourceId = table.Column<Guid>(type: "TEXT", nullable: false),
                AllocatedAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                StartDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                EndDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceAllocations", x => x.Id);
                table.ForeignKey(
                    name: "FK_ResourceAllocations_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ResourceAllocations_Resources_ResourceId",
                    column: x => x.ResourceId,
                    principalTable: "Resources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WorkflowTransitions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                WorkflowId = table.Column<Guid>(type: "TEXT", nullable: false),
                FromStageId = table.Column<Guid>(type: "TEXT", nullable: false),
                ToStageId = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkflowTransitions", x => x.Id);
                table.ForeignKey(
                    name: "FK_WorkflowTransitions_WorkflowStages_WorkflowId_FromStageId",
                    columns: x => new { x.WorkflowId, x.FromStageId },
                    principalTable: "WorkflowStages",
                    principalColumns: new[] { "WorkflowId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkflowTransitions_WorkflowStages_WorkflowId_ToStageId",
                    columns: x => new { x.WorkflowId, x.ToStageId },
                    principalTable: "WorkflowStages",
                    principalColumns: new[] { "WorkflowId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WorkflowTransitions_Workflows_WorkflowId",
                    column: x => x.WorkflowId,
                    principalTable: "Workflows",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TaskItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 8000, nullable: true),
                StageId = table.Column<Guid>(type: "TEXT", nullable: false),
                Priority = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                AssigneeId = table.Column<Guid>(type: "TEXT", nullable: true),
                EstimateHours = table.Column<decimal>(type: "TEXT", precision: 8, scale: 2, nullable: true),
                StartDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                ParentTaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                MilestoneId = table.Column<Guid>(type: "TEXT", nullable: true),
                Tags = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                Order = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TaskItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_TaskItems_Milestones_MilestoneId",
                    column: x => x.MilestoneId,
                    principalTable: "Milestones",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_TaskItems_People_AssigneeId",
                    column: x => x.AssigneeId,
                    principalTable: "People",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_TaskItems_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TaskItems_TaskItems_ParentTaskId",
                    column: x => x.ParentTaskId,
                    principalTable: "TaskItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_TaskItems_WorkflowStages_StageId",
                    column: x => x.StageId,
                    principalTable: "WorkflowStages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Comments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TaskId = table.Column<Guid>(type: "TEXT", nullable: false),
                AuthorId = table.Column<Guid>(type: "TEXT", nullable: true),
                Body = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Comments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Comments_People_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "People",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Comments_TaskItems_TaskId",
                    column: x => x.TaskId,
                    principalTable: "TaskItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "IssueEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                TaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                Severity = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Details = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                Source = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                ResolvedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IssueEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_IssueEntries_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_IssueEntries_TaskItems_TaskId",
                    column: x => x.TaskId,
                    principalTable: "TaskItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "TaskDependencies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TaskId = table.Column<Guid>(type: "TEXT", nullable: false),
                DependsOnTaskId = table.Column<Guid>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TaskDependencies", x => x.Id);
                table.ForeignKey(
                    name: "FK_TaskDependencies_TaskItems_DependsOnTaskId",
                    column: x => x.DependsOnTaskId,
                    principalTable: "TaskItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TaskDependencies_TaskItems_TaskId",
                    column: x => x.TaskId,
                    principalTable: "TaskItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TestCases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                TaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Target = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TestCases", x => x.Id);
                table.ForeignKey(
                    name: "FK_TestCases_Projects_ProjectId",
                    column: x => x.ProjectId,
                    principalTable: "Projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TestCases_TaskItems_TaskId",
                    column: x => x.TaskId,
                    principalTable: "TaskItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "TimeEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TaskId = table.Column<Guid>(type: "TEXT", nullable: false),
                PersonId = table.Column<Guid>(type: "TEXT", nullable: true),
                Hours = table.Column<decimal>(type: "TEXT", precision: 8, scale: 2, nullable: false),
                LoggedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TimeEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_TimeEntries_People_PersonId",
                    column: x => x.PersonId,
                    principalTable: "People",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_TimeEntries_TaskItems_TaskId",
                    column: x => x.TaskId,
                    principalTable: "TaskItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ChangeLogs_EntityType_EntityId_Timestamp",
            table: "ChangeLogs",
            columns: new[] { "EntityType", "EntityId", "Timestamp" });

        migrationBuilder.CreateIndex(
            name: "IX_ChangeLogs_ProjectId_Timestamp",
            table: "ChangeLogs",
            columns: new[] { "ProjectId", "Timestamp" });

        migrationBuilder.CreateIndex(
            name: "IX_ChangeLogs_Timestamp",
            table: "ChangeLogs",
            column: "Timestamp");

        migrationBuilder.CreateIndex(
            name: "IX_Comments_AuthorId",
            table: "Comments",
            column: "AuthorId");

        migrationBuilder.CreateIndex(
            name: "IX_Comments_TaskId",
            table: "Comments",
            column: "TaskId");

        migrationBuilder.CreateIndex(
            name: "IX_IssueEntries_ProjectId",
            table: "IssueEntries",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_IssueEntries_Status_Severity",
            table: "IssueEntries",
            columns: new[] { "Status", "Severity" });

        migrationBuilder.CreateIndex(
            name: "IX_IssueEntries_TaskId",
            table: "IssueEntries",
            column: "TaskId");

        migrationBuilder.CreateIndex(
            name: "IX_Milestones_ProjectId",
            table: "Milestones",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_People_Email",
            table: "People",
            column: "Email",
            unique: true,
            filter: "[Email] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectMembers_PersonId",
            table: "ProjectMembers",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectMembers_ProjectId_PersonId",
            table: "ProjectMembers",
            columns: new[] { "ProjectId", "PersonId" },
            unique: true,
            filter: "[LeftAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectMembers_RoleId",
            table: "ProjectMembers",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_ProjectNotes_ProjectId",
            table: "ProjectNotes",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_Projects_Key",
            table: "Projects",
            column: "Key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Projects_Status",
            table: "Projects",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_Projects_WorkflowId",
            table: "Projects",
            column: "WorkflowId");

        migrationBuilder.CreateIndex(
            name: "IX_RepositoryLinks_ProjectId",
            table: "RepositoryLinks",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceAllocations_ProjectId",
            table: "ResourceAllocations",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceAllocations_ResourceId",
            table: "ResourceAllocations",
            column: "ResourceId");

        migrationBuilder.CreateIndex(
            name: "IX_Roles_Name",
            table: "Roles",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TaskDependencies_DependsOnTaskId",
            table: "TaskDependencies",
            column: "DependsOnTaskId");

        migrationBuilder.CreateIndex(
            name: "IX_TaskDependencies_TaskId_DependsOnTaskId",
            table: "TaskDependencies",
            columns: new[] { "TaskId", "DependsOnTaskId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TaskItems_AssigneeId",
            table: "TaskItems",
            column: "AssigneeId");

        migrationBuilder.CreateIndex(
            name: "IX_TaskItems_MilestoneId",
            table: "TaskItems",
            column: "MilestoneId");

        migrationBuilder.CreateIndex(
            name: "IX_TaskItems_ParentTaskId",
            table: "TaskItems",
            column: "ParentTaskId");

        migrationBuilder.CreateIndex(
            name: "IX_TaskItems_ProjectId_StageId_Order",
            table: "TaskItems",
            columns: new[] { "ProjectId", "StageId", "Order" });

        migrationBuilder.CreateIndex(
            name: "IX_TaskItems_StageId",
            table: "TaskItems",
            column: "StageId");

        migrationBuilder.CreateIndex(
            name: "IX_TestCases_ProjectId",
            table: "TestCases",
            column: "ProjectId");

        migrationBuilder.CreateIndex(
            name: "IX_TestCases_TaskId",
            table: "TestCases",
            column: "TaskId");

        migrationBuilder.CreateIndex(
            name: "IX_TimeEntries_PersonId",
            table: "TimeEntries",
            column: "PersonId");

        migrationBuilder.CreateIndex(
            name: "IX_TimeEntries_TaskId",
            table: "TimeEntries",
            column: "TaskId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkflowStages_WorkflowId_Name",
            table: "WorkflowStages",
            columns: new[] { "WorkflowId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WorkflowStages_WorkflowId_Order",
            table: "WorkflowStages",
            columns: new[] { "WorkflowId", "Order" });

        migrationBuilder.CreateIndex(
            name: "IX_WorkflowTransitions_WorkflowId_FromStageId_ToStageId",
            table: "WorkflowTransitions",
            columns: new[] { "WorkflowId", "FromStageId", "ToStageId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WorkflowTransitions_WorkflowId_ToStageId",
            table: "WorkflowTransitions",
            columns: new[] { "WorkflowId", "ToStageId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ChangeLogs");

        migrationBuilder.DropTable(
            name: "Comments");

        migrationBuilder.DropTable(
            name: "IssueEntries");

        migrationBuilder.DropTable(
            name: "ProjectMembers");

        migrationBuilder.DropTable(
            name: "ProjectNotes");

        migrationBuilder.DropTable(
            name: "RepositoryLinks");

        migrationBuilder.DropTable(
            name: "ResourceAllocations");

        migrationBuilder.DropTable(
            name: "TaskDependencies");

        migrationBuilder.DropTable(
            name: "TestCases");

        migrationBuilder.DropTable(
            name: "TimeEntries");

        migrationBuilder.DropTable(
            name: "WorkflowTransitions");

        migrationBuilder.DropTable(
            name: "Roles");

        migrationBuilder.DropTable(
            name: "Resources");

        migrationBuilder.DropTable(
            name: "TaskItems");

        migrationBuilder.DropTable(
            name: "Milestones");

        migrationBuilder.DropTable(
            name: "People");

        migrationBuilder.DropTable(
            name: "WorkflowStages");

        migrationBuilder.DropTable(
            name: "Projects");

        migrationBuilder.DropTable(
            name: "Workflows");
    }
}
