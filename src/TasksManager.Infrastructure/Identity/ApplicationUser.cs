using Microsoft.AspNetCore.Identity;

namespace TasksManager.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
}
