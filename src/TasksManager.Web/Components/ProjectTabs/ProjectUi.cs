using TasksManager.Domain.Enums;

namespace TasksManager.Web.Components.ProjectTabs;

/// <summary>Small presentation helpers shared by the project workspace tabs.</summary>
public static class ProjectUi
{
    public static string Date(DateTime? value) => value?.ToString("yyyy-MM-dd") ?? "—";

    public static string DateTimeText(DateTime value) => value.ToString("yyyy-MM-dd HH:mm");

    public static string CategoryTone(StageCategory category) => category switch
    {
        StageCategory.Todo => "neutral",
        StageCategory.InProgress => "cyan",
        _ => "lime"
    };

    public static string TestTone(TestCaseStatus status) => status switch
    {
        TestCaseStatus.Passing => "lime",
        TestCaseStatus.Failing => "red",
        TestCaseStatus.Written => "cyan",
        TestCaseStatus.Skipped => "amber",
        _ => "neutral"
    };

    public static string SeverityTone(IssueSeverity severity) => severity switch
    {
        IssueSeverity.Critical => "red",
        IssueSeverity.Error => "pink",
        IssueSeverity.Warning => "amber",
        _ => "cyan"
    };

    public static string IssueStatusTone(IssueStatus status) => status switch
    {
        IssueStatus.Open => "red",
        IssueStatus.Acknowledged => "amber",
        _ => "lime"
    };

    public static string ActionTone(AuditAction action) => action switch
    {
        AuditAction.Created => "lime",
        AuditAction.Deleted => "red",
        _ => "cyan"
    };

    /// <summary>Safe hex colour for inline styles (falls back to violet).</summary>
    public static string SafeColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return "#8b5cf6";
        }

        var c = color.Trim();
        return c.Length is 4 or 7 && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit) ? c : "#8b5cf6";
    }
}
