using TasksManager.Domain.Common;

namespace TasksManager.Domain.Rules;

public static class RepositoryUrlRules
{
    public const int MaxUrlLength = 500;

    public static bool IsValidRepositoryUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Length > MaxUrlLength)
        {
            return false;
        }

        if (!string.Equals(url, url.Trim(), StringComparison.Ordinal))
        {
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
        {
            return false;
        }

        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, "ssh", StringComparison.OrdinalIgnoreCase);
    }

    public static string Validate(string? url)
    {
        if (!IsValidRepositoryUrl(url))
        {
            throw new DomainValidationException(
                $"Repository URL must be a well-formed http, https, or ssh URI (max {MaxUrlLength} characters).");
        }

        return url!;
    }
}
