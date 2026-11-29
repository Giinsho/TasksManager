# TasksManager

A private-hostable, Asana-inspired Tasks Manager built with **ASP.NET Core Blazor (Interactive Server, .NET 11)**, **Entity Framework Core**, and **SQLite**, styled with a custom dark-gray theme and pop accent colors.

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) (`11.0.100` or later)
- Optional (for containerized deployment): Docker & Docker Compose

## Quickstart

### 1. Restore Local Tools & Dependencies

```bash
dotnet tool restore
dotnet restore TasksManager.sln
```

### 2. Build (Zero-Warning Policy)

```bash
dotnet build TasksManager.sln -warnaserror
```

### 3. Run Automated Tests

```bash
dotnet test TasksManager.sln
```

### 4. Run Locally

```bash
dotnet run --project src/TasksManager.Web
```

Database migrations and idempotent demo seed data are applied automatically on startup.

### 5. Run with Docker Compose

```bash
docker compose up -d --build
```

The application listens on `http://localhost:8080` and persists its SQLite database in the named Docker volume `tasksmanager_data` mounted at `/app/data/tasksmanager.db`.

### EF Core Migrations (Local Tooling)

```bash
dotnet tool run dotnet-ef migrations add <MigrationName> --project src/TasksManager.Infrastructure --startup-project src/TasksManager.Web
```

## Architecture

TasksManager follows Clean Architecture across four source projects and dedicated test suites:

- **`src/TasksManager.Domain`**: Dependency-free domain layer (`Guid.CreateVersion7()` primary keys, UTC `DateTime` timestamps), 19 entities, 9 enums, computed properties (`Duration`, `IsOverdue`, `LoggedHours`), and domain invariants (stage transition rules, per-project WIP limits, dependency/parent DAG cycle detection, date validation, workflow import rules).
- **`src/TasksManager.Application`**: Service interfaces and implementations, DTOs, hand-written validators, workflow JSON export/import, and persistence abstractions.
- **`src/TasksManager.Infrastructure`**: EF Core 11 SQLite `AppDbContext`, entity configurations, migrations, `AuditInterceptor` (`SaveChangesInterceptor` recording `ChangeLog` JSON field diffs), and idempotent `DbSeeder`.
- **`src/TasksManager.Web`**: Blazor Web App (`InteractiveServer`) with hand-written dark-theme CSS (`wwwroot/css/theme.css`), reusable UI components, dashboard, projects workspace (Overview, Board, List, Timeline, Team, Resources, Repos & Info, Tests, Issues, History), people/roles workload views, workflow editor, issues tracker, and settings.
- **`tests/`**:
  - `TasksManager.Domain.Tests` (xUnit unit tests)
  - `TasksManager.Application.Tests` (xUnit + SQLite in-memory tests)
  - `TasksManager.Web.Tests` (bUnit tests for shared components and pages)
  - `TasksManager.Web.IntegrationTests` (`WebApplicationFactory<Program>` smoke tests of all main routes against a temp SQLite DB)

