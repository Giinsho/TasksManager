using Bunit;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TasksManager.Application;
using TasksManager.Infrastructure;
using TasksManager.Infrastructure.Persistence;
using TasksManager.Web.Components.Pages;
using TasksManager.Web.Services;

namespace TasksManager.Web.Tests;

/// <summary>Renders pages with the real Application/Infrastructure stack on a throwaway SQLite file.</summary>
public abstract class PageTestBase : BunitContext
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"tasksmanager-bunit-{Guid.NewGuid():N}.db");

    protected PageTestBase()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddApplication();
        Services.AddInfrastructure($"Data Source={_dbPath}");
        Services.AddScoped<IToastService, ToastService>();
        MigrateAndSeed();
    }

    private void MigrateAndSeed()
    {
        var factory = Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        using var db = factory.CreateDbContext();
        db.Database.Migrate();
        DbSeeder.SeedAsync(db).GetAwaiter().GetResult();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            SqliteConnection.ClearAllPools();
            try { File.Delete(_dbPath); } catch (IOException) { }
        }
    }
}
public class GlobalPageTests : PageTestBase
{
    [Fact]
    public void Dashboard_Renders()
    {
        var cut = Render<Dashboard>();
        cut.WaitForState(() => !string.IsNullOrWhiteSpace(cut.Markup), TimeSpan.FromSeconds(10));
        Assert.DoesNotContain("Unhandled", cut.Markup);
    }

    [Fact]
    public void Workflows_Renders()
    {
        var cut = Render<Workflows>();
        cut.WaitForState(() => !string.IsNullOrWhiteSpace(cut.Markup), TimeSpan.FromSeconds(10));
        Assert.NotEmpty(cut.Markup);
    }

    [Fact]
    public void Roles_Renders()
    {
        var cut = Render<Roles>();
        cut.WaitForState(() => !string.IsNullOrWhiteSpace(cut.Markup), TimeSpan.FromSeconds(10));
        Assert.NotEmpty(cut.Markup);
    }

    [Fact]
    public void Issues_Renders()
    {
        var cut = Render<Issues>();
        cut.WaitForState(() => !string.IsNullOrWhiteSpace(cut.Markup), TimeSpan.FromSeconds(10));
        Assert.NotEmpty(cut.Markup);
    }

    [Fact]
    public void Settings_Renders()
    {
        var cut = Render<Settings>();
        cut.WaitForState(() => !string.IsNullOrWhiteSpace(cut.Markup), TimeSpan.FromSeconds(10));
        Assert.NotEmpty(cut.Markup);
    }

    [Fact]
    public void People_Renders()
    {
        var cut = Render<People>();
        cut.WaitForState(() => !string.IsNullOrWhiteSpace(cut.Markup), TimeSpan.FromSeconds(10));
        Assert.NotEmpty(cut.Markup);
    }

    [Fact]
    public void Projects_Renders()
    {
        var cut = Render<Projects>();
        cut.WaitForState(() => !string.IsNullOrWhiteSpace(cut.Markup), TimeSpan.FromSeconds(10));
        Assert.NotEmpty(cut.Markup);
    }

    [Fact]
    public async Task ProjectDetail_RendersSeededProject()
    {
        var projects = await Services.GetRequiredService<TasksManager.Application.Interfaces.IProjectService>()
            .GetProjectsAsync();
        Assert.NotEmpty(projects);

        var cut = Render<ProjectDetail>(p => p.Add(x => x.Id, projects[0].Id));
        cut.WaitForState(() => !string.IsNullOrWhiteSpace(cut.Markup), TimeSpan.FromSeconds(10));
        Assert.Contains(projects[0].Name, cut.Markup);
    }
}

