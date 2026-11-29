using TasksManager.Application.Interfaces;

namespace TasksManager.Infrastructure.Identity;

public sealed class SingleUserCurrentUserService : ICurrentUserService
{
    public string? UserId => "local-admin";
    public string DisplayName => "Local Admin";
    public bool IsAuthenticated => true;
}
