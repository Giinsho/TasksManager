namespace TasksManager.Application.Interfaces.Persistence;

public interface IAppSessionFactory
{
    Task<IAppSession> CreateSessionAsync(CancellationToken ct = default);
}
