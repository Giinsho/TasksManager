using TasksManager.Domain.Common;

namespace TasksManager.Domain.Rules;

public static class ProjectKeyRules
{
    public static bool IsValidProjectKey(string? key)
    {
        if (string.IsNullOrEmpty(key) || key.Length < 2 || key.Length > 16)
        {
            return false;
        }

        foreach (var ch in key)
        {
            if (ch is not ((>= 'A' and <= 'Z') or (>= '0' and <= '9')))
            {
                return false;
            }
        }

        return true;
    }

    public static string Validate(string? key)
    {
        if (!IsValidProjectKey(key))
        {
            throw new DomainValidationException(
                "Project key must be 2 to 16 uppercase alphanumeric characters (^[A-Z0-9]{2,16}$).");
        }

        return key!;
    }
}
