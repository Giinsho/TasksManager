using TasksManager.Domain.Common;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Tests;

public class DateRangeRulesTests
{
    public static TheoryData<DateTime?, DateTime?> NullEndpointsData => new()
    {
        { null, null },
        { new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc), null },
        { null, new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc) }
    };

    [Theory]
    [MemberData(nameof(NullEndpointsData))]
    public void ValidateDateRange_NullEndpoints_Succeeds(DateTime? startDate, DateTime? endDate)
    {
        var exception = Record.Exception(() => DateRangeRules.ValidateDateRange(startDate, endDate));

        Assert.Null(exception);
    }

    [Fact]
    public void ValidateDateRange_EqualDates_Succeeds()
    {
        var date = new DateTime(2026, 5, 15, 0, 0, 0, DateTimeKind.Utc);

        var exception = Record.Exception(() => DateRangeRules.ValidateDateRange(date, date));

        Assert.Null(exception);
    }

    [Fact]
    public void ValidateDateRange_EndBeforeStart_ThrowsDomainValidationException()
    {
        var start = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 5, 9, 23, 59, 59, DateTimeKind.Utc);

        Assert.Throws<DomainValidationException>(() => DateRangeRules.ValidateDateRange(start, end));
    }

    [Fact]
    public void ValidateDateRange_TimezoneAdjustedEndEarlierInUtc_ThrowsDomainValidationException()
    {
        var utcStart = new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc);
        var localBeforeInUtc = utcStart.AddMinutes(-5).ToLocalTime();

        Assert.Throws<DomainValidationException>(() =>
            DateRangeRules.ValidateDateRange(utcStart, localBeforeInUtc));
    }

    [Fact]
    public void ValidateMembershipDates_LeftBeforeJoined_ThrowsDomainValidationException()
    {
        var joined = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);
        var left = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);

        Assert.Throws<DomainValidationException>(() =>
            DateRangeRules.ValidateMembershipDates(joined, left));
    }

    [Fact]
    public void UtcDateTime_Normalize_PreservesUnspecifiedCalendarDateAndConvertsLocal()
    {
        var unspecified = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Unspecified);
        var normalized = UtcDateTime.Normalize(unspecified);

        Assert.Equal(DateTimeKind.Utc, normalized.Kind);
        Assert.Equal(new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc), normalized);
    }
}
