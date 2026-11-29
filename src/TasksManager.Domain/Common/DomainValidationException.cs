namespace TasksManager.Domain.Common;

public sealed class DomainValidationException : DomainException
{
    public IReadOnlyList<string> Errors { get; }

    public DomainValidationException(string message) : base(message)
    {
        Errors = [message];
    }

    public DomainValidationException(string message, Exception innerException) : base(message, innerException)
    {
        Errors = [message];
    }

    public DomainValidationException(IEnumerable<string> errors)
        : base(BuildMessage(errors))
    {
        Errors = errors.ToArray();
        if (Errors.Count == 0)
        {
            throw new ArgumentException("At least one validation error must be provided.", nameof(errors));
        }
    }

    private static string BuildMessage(IEnumerable<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return string.Join(" ", errors);
    }
}
