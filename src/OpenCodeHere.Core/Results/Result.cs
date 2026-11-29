using System.Diagnostics.CodeAnalysis;

namespace OpenCodeHere.Core.Results;

public readonly record struct Failure(FailureKind Kind, string Message)
{
    public static Failure Usage(string message) => new(FailureKind.Usage, message);

    public static Failure MissingDependency(string message) => new(FailureKind.MissingDependency, message);

    public static Failure NotInitialized(string projectDirectory) =>
        new(FailureKind.NotInitialized, $"not an OpenCodeHere project: {projectDirectory}");

    public static Failure Generic(string message) => new(FailureKind.Generic, message);
}

public sealed class Result<T>
{
    private Result(T? value, Failure? failure)
    {
        Value = value;
        Failure = failure;
    }

    public T? Value { get; }

    public Failure? Failure { get; }

    public bool IsSuccess => Failure is null;

    [SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Factory methods on Result<T> are idiomatic.")]
    public static Result<T> Ok(T value) => new(value, null);

    [SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Factory methods on Result<T> are idiomatic.")]
    public static Result<T> Fail(Failure failure) => new(default, failure);

    // Failures convert implicitly so a use case can `return Failure.X(...)` directly;
    // success is always explicit (`Result<T>.Ok(...)`) so a value never becomes a
    // result by accident.
    public static implicit operator Result<T>(Failure failure) => Fail(failure);
}
