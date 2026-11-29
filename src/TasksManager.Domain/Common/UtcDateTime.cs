namespace TasksManager.Domain.Common;

public static class UtcDateTime
{
    public static DateTime Normalize(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public static DateTime? Normalize(DateTime? value) =>
        value.HasValue ? Normalize(value.Value) : null;

    public static DateTime NormalizeDate(DateTime value) =>
        DateTime.SpecifyKind(Normalize(value).Date, DateTimeKind.Utc);

    public static DateTime? NormalizeDate(DateTime? value) =>
        value.HasValue ? NormalizeDate(value.Value) : null;
}
