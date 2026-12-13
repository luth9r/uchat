namespace uchat_server.Domain.Common;

public static class Ensure
{
    public static TextEnsure Text(string? value, Error emptyError) =>
        string.IsNullOrWhiteSpace(value)
            ? new TextEnsure(Result.Failure<string>(emptyError))
            : new TextEnsure(Result.Success(value.Trim()));
}

public readonly struct TextEnsure
{
    public Result<string> Result { get; }

    internal TextEnsure(Result<string> result) => Result = result;

    public TextEnsure MinLength(int minLength, Error tooShortError) =>
        Result.IsFailure || Result.Value.Length >= minLength
            ? this
            : new TextEnsure(Domain.Common.Result.Failure<string>(tooShortError));

    public TextEnsure MaxLength(int maxLength, Error tooLongError) =>
        Result.IsFailure || Result.Value.Length <= maxLength
            ? this
            : new TextEnsure(Domain.Common.Result.Failure<string>(tooLongError));

    public TextEnsure Matches(Func<string, bool> predicate, Error invalidFormatError) =>
        Result.IsFailure || predicate(Result.Value)
            ? this
            : new TextEnsure(Domain.Common.Result.Failure<string>(invalidFormatError));

    public static implicit operator Result<string>(TextEnsure ensure) => ensure.Result;
}
