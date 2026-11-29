using TasksManager.Domain.Common;

namespace TasksManager.Domain.Rules;

public static class DateRangeRules
{
    public static void ValidateDateRange(
        DateTime? startDate,
        DateTime? endDate,
        string startFieldName = "StartDate",
        string endFieldName = "DueDate")
    {
        if (!startDate.HasValue || !endDate.HasValue)
        {
            return;
        }

        var utcStart = UtcDateTime.Normalize(startDate.Value);
        var utcEnd = UtcDateTime.Normalize(endDate.Value);

        if (utcEnd < utcStart)
        {
            throw new DomainValidationException(
                $"{endFieldName} ({utcEnd:O}) cannot be earlier than {startFieldName} ({utcStart:O}).");
        }
    }

    public static void ValidateMembershipDates(DateTime joinedAt, DateTime? leftAt)
    {
        ValidateDateRange(joinedAt, leftAt, "JoinedAt", "LeftAt");
    }
}
