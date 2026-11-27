namespace Och.Application.Results;

/// <summary>
/// Outcome of an operation that can fail for an expected reason. Programmer errors
/// (bad arguments that should have been validated, null refs) use exceptions instead.
/// </summary>
#pragma warning disable CA1000 // Static factory members on Result<T> are intentional and idiomatic.
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(bool isSuccess, T? value, string? error)
    {
        IsSuccess = isSuccess;
        _value = value;
        Error = error;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    /// <summary>Non-null when <see cref="IsSuccess"/> is true.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot read Value of a failed result.");

    /// <summary>Human-readable reason; non-null when <see cref="IsFailure"/> is true.</summary>
    public string? Error { get; }

    /// <summary>Optional machine-readable failure kind, used to pick an exit code.</summary>
    public FailureKind FailureKind { get; private init; } = FailureKind.None;

    public static Result<T> Ok(T value) => new(true, value, null);

    public static Result<T> Fail(string error, FailureKind kind = FailureKind.Generic) =>
        new(false, default, error) { FailureKind = kind };

    public Result<TOut> Map<TOut>(Func<T, TOut> map) =>
        IsSuccess ? Result<TOut>.Ok(map(_value!)) : Result<TOut>.Fail(Error!, FailureKind);

    public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> bind) =>
        IsSuccess ? bind(_value!) : Result<TOut>.Fail(Error!, FailureKind);

    public static implicit operator Result<T>(T value) => Ok(value);
}
#pragma warning restore CA1000

/// <summary>
/// Coarse failure categories mapped to process exit codes by the CLI layer.
/// </summary>
public enum FailureKind
{
    None = 0,

    /// <summary>Generic runtime failure (exit 1).</summary>
    Generic,

    /// <summary>Bad arguments or usage (exit 2).</summary>
    Usage,

    /// <summary>Required external tool (docker) missing/unreachable (exit 3).</summary>
    MissingDependency,
}
