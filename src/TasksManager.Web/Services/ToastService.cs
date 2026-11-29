namespace TasksManager.Web.Services;

public enum ToastLevel
{
    Info,
    Success,
    Warning,
    Error
}

public sealed record ToastMessage(
    Guid Id,
    ToastLevel Level,
    string Title,
    string? Message,
    DateTime CreatedAt);

public interface IToastService
{
    IReadOnlyList<ToastMessage> Messages { get; }
    event Action? OnChange;

    void ShowSuccess(string title, string? message = null);
    void ShowError(string title, string? message = null);
    void ShowWarning(string title, string? message = null);
    void ShowInfo(string title, string? message = null);
    void Dismiss(Guid id);
    void Clear();
}

public sealed class ToastService : IToastService
{
    private const int MaxVisibleToasts = 5;
    private readonly List<ToastMessage> _messages = [];
    private readonly Lock _lock = new();

    public IReadOnlyList<ToastMessage> Messages
    {
        get
        {
            lock (_lock)
            {
                return _messages.ToList();
            }
        }
    }

    public event Action? OnChange;

    public void ShowSuccess(string title, string? message = null) =>
        Add(ToastLevel.Success, title, message);

    public void ShowError(string title, string? message = null) =>
        Add(ToastLevel.Error, title, message);

    public void ShowWarning(string title, string? message = null) =>
        Add(ToastLevel.Warning, title, message);

    public void ShowInfo(string title, string? message = null) =>
        Add(ToastLevel.Info, title, message);

    public void Dismiss(Guid id)
    {
        bool changed;
        lock (_lock)
        {
            changed = _messages.RemoveAll(m => m.Id == id) > 0;
        }

        if (changed)
        {
            OnChange?.Invoke();
        }
    }

    public void Clear()
    {
        bool changed;
        lock (_lock)
        {
            changed = _messages.Count > 0;
            _messages.Clear();
        }

        if (changed)
        {
            OnChange?.Invoke();
        }
    }

    private void Add(ToastLevel level, string title, string? message)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        var toast = new ToastMessage(
            Guid.CreateVersion7(),
            level,
            title.Trim(),
            string.IsNullOrWhiteSpace(message) ? null : message.Trim(),
            DateTime.UtcNow);

        lock (_lock)
        {
            _messages.Add(toast);
            while (_messages.Count > MaxVisibleToasts)
            {
                _messages.RemoveAt(0);
            }
        }

        OnChange?.Invoke();
    }
}
