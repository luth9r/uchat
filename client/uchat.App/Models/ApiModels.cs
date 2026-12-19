namespace uchat.App.Models;

public enum SseConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Reconnecting,
}

public sealed record ApiResult(bool IsSuccess, string? ErrorMessage)
{
    public static ApiResult Success() => new(true, null);
    public static ApiResult Failure(string errorMessage) => new(false, errorMessage);
    public static ApiResult<T> Success<T>(T value) => new(true, value, null);
    public static ApiResult<T> Failure<T>(string errorMessage) => new(false, default, errorMessage);
}

public sealed record ApiResult<T>(bool IsSuccess, T? Value, string? ErrorMessage);
