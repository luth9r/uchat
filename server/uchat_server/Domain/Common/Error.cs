namespace uchat_server.Domain.Common;

public enum ErrorType
{
    Validation = 0,
    NotFound = 1,
    Unauthorized = 2,
    Forbidden = 3,
    Conflict = 4,
}

public sealed record Error(string Code, string Message, ErrorType Type)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Validation);

    public static Error Validation(string code, string message) =>
        new(code, message, ErrorType.Validation);

    public static Error NotFound(string code, string message) =>
        new(code, message, ErrorType.NotFound);

    public static Error Unauthorized(string code, string message) =>
        new(code, message, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string message) =>
        new(code, message, ErrorType.Forbidden);

    public static Error Conflict(string code, string message) =>
        new(code, message, ErrorType.Conflict);
}
