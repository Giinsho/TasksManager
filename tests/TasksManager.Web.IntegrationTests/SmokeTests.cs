using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TasksManager.Application.Interfaces;

namespace TasksManager.Web.IntegrationTests;

public sealed class TasksManagerFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"tasksmanager-it-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}"
            }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(_dbPath); } catch (IOException) { }
        }
    }
}

public class SmokeTests : IClassFixture<TasksManagerFactory>
{
    private readonly TasksManagerFactory _factory;
    private readonly HttpClient _client;

    public SmokeTests(TasksManagerFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("/", "Dashboard")]
    [InlineData("/projects", "Projects")]
    [InlineData("/people", "People &amp; Workload")]
    [InlineData("/roles", "Roles")]
    [InlineData("/workflows", "Workflows")]
    [InlineData("/issues", "Issues")]
    [InlineData("/settings", "Settings")]
    public async Task MainRoutes_ReturnSuccessHtml(string url, string expectedMarker)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("text/html", response.Content.Headers.ContentType?.MediaType is { } t ? t : "");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<html", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Unhandled", html);
        Assert.Contains(expectedMarker, html);
    }

    [Fact]
    public async Task UnknownRoute_DoesNotReturnServerError()
    {
        var response = await _client.GetAsync("/definitely-not-a-page");
        Assert.True((int)response.StatusCode < 500, $"Got {(int)response.StatusCode}");
    }

    [Fact]
    public async Task ProjectDetail_RendersForSeededProject()
    {
        using var scope = _factory.Services.CreateScope();
        var projects = await scope.ServiceProvider.GetRequiredService<IProjectService>().GetProjectsAsync();
        Assert.NotEmpty(projects);

        var response = await _client.GetAsync($"/projects/{projects[0].Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Unhandled", html);
    }

    [Theory]
    [InlineData("overview")]
    [InlineData("tasks")]
    [InlineData("timeline")]
    [InlineData("people")]
    [InlineData("resources")]
    [InlineData("workflow")]
    [InlineData("repos")]
    [InlineData("tests")]
    [InlineData("issues")]
    [InlineData("history")]
    public async Task ProjectDetail_EachTabRenders(string tab)
    {
        using var scope = _factory.Services.CreateScope();
        var projects = await scope.ServiceProvider.GetRequiredService<IProjectService>().GetProjectsAsync();

        var response = await _client.GetAsync($"/projects/{projects[0].Id}?tab={tab}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProjectsPage_ListsSeededData()
    {
        using var scope = _factory.Services.CreateScope();
        var projects = await scope.ServiceProvider.GetRequiredService<IProjectService>().GetProjectsAsync();
        var html = await _client.GetStringAsync("/projects");
        Assert.DoesNotContain("Unhandled", html);
        Assert.NotEmpty(projects);
        Assert.Contains("TasksManager Core", html);
        Assert.Contains("Client Portal v2", html);
        Assert.Contains("TMC", html);
        Assert.Contains("CP2", html);
    }

    [Theory]
    [InlineData("overview", "Stage Breakdown")]
    [InlineData("tasks", "class=\"kanban\"")]
    [InlineData("timeline", "data-testid=\"timeline-tab\"")]
    [InlineData("people", "data-testid=\"people-tab\"")]
    [InlineData("resources", "data-testid=\"resources-tab\"")]
    [InlineData("workflow", "data-testid=\"workflow-tab\"")]
    [InlineData("repos", "data-testid=\"repos-tab\"")]
    [InlineData("tests", "data-testid=\"tests-tab\"")]
    [InlineData("issues", "data-testid=\"issues-tab\"")]
    [InlineData("history", "data-testid=\"history-tab\"")]
    [InlineData("board", "class=\"kanban\"")]
    [InlineData("list", "data-testid=\"tasks-list-table\"")]
    [InlineData("team", "data-testid=\"people-tab\"")]
    [InlineData("nonexistent-tab", "Stage Breakdown")]
    public async Task ProjectDetail_AllTabsAliasesAndFallback_RenderExpectedSsrMarkers(string tab, string expectedMarker)
    {
        using var scope = _factory.Services.CreateScope();
        var projects = await scope.ServiceProvider.GetRequiredService<IProjectService>().GetProjectsAsync();
        var tmc = projects.First(p => p.Key == "TMC");

        var response = await _client.GetAsync($"/projects/{tmc.Id}?tab={tab}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("text/html", response.Content.Headers.ContentType?.MediaType ?? string.Empty);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Unhandled", html);
        Assert.Contains(expectedMarker, html);

        if (tab is "board" or "tasks")
        {
            Assert.Contains("class=\"on\" data-testid=\"view-board-btn\"", html);
            Assert.DoesNotContain("class=\"on\" data-testid=\"view-list-btn\"", html);
            Assert.DoesNotContain("data-testid=\"tasks-list-table\"", html);
        }
        else if (tab == "list")
        {
            Assert.Contains("class=\"on\" data-testid=\"view-list-btn\"", html);
            Assert.DoesNotContain("class=\"on\" data-testid=\"view-board-btn\"", html);
            Assert.DoesNotContain("class=\"kanban\"", html);
        }
    }

    [Theory]
    [InlineData("TMC", "TasksManager Core")]
    [InlineData("CP2", "Client Portal v2")]
    [InlineData("LEG", "Legacy Triage")]
    public async Task ProjectDetail_AllSeededProjects_RenderSuccessfully(string key, string expectedName)
    {
        using var scope = _factory.Services.CreateScope();
        var projects = await scope.ServiceProvider.GetRequiredService<IProjectService>().GetProjectsAsync(includeArchived: true);
        var project = projects.First(p => p.Key == key);

        var response = await _client.GetAsync($"/projects/{project.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("text/html", response.Content.Headers.ContentType?.MediaType ?? string.Empty);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Unhandled", html);
        Assert.Contains(expectedName, html);
    }

    [Fact]
    public async Task ProjectDetail_UnknownProjectId_RendersNotFoundEmptyState()
    {
        var response = await _client.GetAsync($"/projects/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("text/html", response.Content.Headers.ContentType?.MediaType ?? string.Empty);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Unhandled", html);
        Assert.Contains("Project not found", html);
    }
}
