namespace ContosoDashboard.Services;

public enum DocumentOperationStatus
{
    Success,
    ValidationError,
    Forbidden,
    NotFound,
    Conflict,
    Failure
}

public sealed record DocumentOperationResult<T>(
    DocumentOperationStatus Status,
    T? Value,
    string? Message,
    bool NotificationWarning = false)
{
    public bool Succeeded => Status == DocumentOperationStatus.Success;

    public static DocumentOperationResult<T> Success(T value, bool notificationWarning = false) =>
        new(DocumentOperationStatus.Success, value, null, notificationWarning);

    public static DocumentOperationResult<T> Failure(
        DocumentOperationStatus status,
        string message) =>
        new(status, default, message);
}
