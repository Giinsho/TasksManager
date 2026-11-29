using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TasksManager.Application.Interfaces;
using TasksManager.Application.Interfaces.Persistence;
using TasksManager.Application.Services;
using TasksManager.Infrastructure.Identity;
using TasksManager.Infrastructure.Persistence;
using TasksManager.Infrastructure.Stores;

namespace TasksManager.Application.Tests.Fixtures;

public sealed class TestTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public TestTimeProvider(DateTimeOffset? initialUtcNow = null)
    {
        _utcNow = initialUtcNow ?? new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);
    }

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow.ToUniversalTime();
}

public sealed class TestDbContextFactory : IDbContextFactory<AppDbContext>
{
    private readonly DbContextOptions<AppDbContext> _options;

    public TestDbContextFactory(DbContextOptions<AppDbContext> options)
    {
        _options = options;
    }

    public AppDbContext CreateDbContext() => new(_options);

    public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new AppDbContext(_options));
}

public sealed class TestWorkspace : IAsyncLifetime
{
    private SqliteConnection? _connection;
    private TestDbContextFactory? _dbFactory;

    public TestTimeProvider Time { get; } = new();
    public ICurrentUserService CurrentUser { get; } = new SingleUserCurrentUserService();
    public IAppSessionFactory SessionFactory { get; private set; } = null!;
    public IAppReadStore ReadStore { get; private set; } = null!;

    public IDashboardService DashboardService { get; private set; } = null!;
    public IProjectService ProjectService { get; private set; } = null!;
    public ITaskService TaskService { get; private set; } = null!;
    public IWorkflowService WorkflowService { get; private set; } = null!;
    public IPeopleService PeopleService { get; private set; } = null!;
    public IResourceService ResourceService { get; private set; } = null!;
    public IQualityService QualityService { get; private set; } = null!;
    public IChangeLogService ChangeLogService { get; private set; } = null!;
    public ISettingsService SettingsService { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var interceptor = new AuditInterceptor(CurrentUser, Time);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(interceptor)
            .Options;

        _dbFactory = new TestDbContextFactory(options);

        await using (var db = await _dbFactory.CreateDbContextAsync())
        {
            await db.Database.MigrateAsync();
        }

        SessionFactory = new AppSessionFactory(_dbFactory, Time);
        ReadStore = new AppReadStore(_dbFactory);

        DashboardService = new DashboardService(ReadStore, Time);
        ProjectService = new ProjectService(SessionFactory, ReadStore, Time);
        TaskService = new TaskService(SessionFactory, ReadStore, Time);
        WorkflowService = new WorkflowService(SessionFactory, ReadStore, Time);
        PeopleService = new PeopleService(SessionFactory, ReadStore, Time);
        ResourceService = new ResourceService(SessionFactory, ReadStore);
        QualityService = new QualityService(SessionFactory, ReadStore, Time);
        ChangeLogService = new ChangeLogService(ReadStore);
        SettingsService = new SettingsService(SessionFactory, ReadStore, CurrentUser);
    }

    public AppDbContext CreateDbContext() => _dbFactory!.CreateDbContext();

    public async Task DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }
}
