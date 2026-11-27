using Och.Application.Models;

namespace Och.Application.Results;

/// <summary>
/// Result of a single step in an ordered pipeline (setup, image, volumes, ...).
/// Each step reports success, an intentional skip, or failure; the pipeline stops on
/// the first failure and passes the message through.
/// </summary>
public abstract record StepOutcome
{
    private StepOutcome() { }

    public abstract string Describe(string stepName);

    public static StepOutcome Done(string? detail = null) => new Success(detail);

    public static StepOutcome Skipped(string reason) => new Skip(reason);

    public static StepOutcome Failed(string reason, FailureKind kind = FailureKind.Generic) =>
        new Failure(reason, kind);

    public sealed record Success(string? Detail) : StepOutcome
    {
        public override string Describe(string stepName) =>
            Detail is null ? $"{stepName}: ok" : $"{stepName}: {Detail}";
    }

    public sealed record Skip(string Reason) : StepOutcome
    {
        public override string Describe(string stepName) => $"{stepName}: skipped ({Reason})";
    }

    public sealed record Failure(string Reason, FailureKind Kind) : StepOutcome
    {
        public override string Describe(string stepName) => $"{stepName}: failed — {Reason}";
    }
}

/// <summary>
/// Overall result of a multi-step run pipeline: the steps that were attempted, in order.
/// </summary>
public sealed class RunOutcome
{
    private readonly List<(string Name, StepOutcome Outcome)> _steps = new();

    public IReadOnlyList<(string Name, StepOutcome Outcome)> Steps => _steps;

    public bool IsSuccess => _steps.All(s => s.Outcome is not StepOutcome.Failure);

    public FailureKind FailureKind =>
        _steps.FirstOrDefault(s => s.Outcome is StepOutcome.Failure).Outcome is StepOutcome.Failure f
            ? f.Kind
            : FailureKind.None;

    public string? FailureMessage =>
        _steps.FirstOrDefault(s => s.Outcome is StepOutcome.Failure).Outcome is StepOutcome.Failure f
            ? $"{_steps.First(s => s.Outcome is StepOutcome.Failure).Name}: {f.Reason}"
            : null;

    /// <summary>The assembled run spec, when the pipeline reached assembly (used by --dry-run).</summary>
    public ContainerRunSpec? RunSpec { get; set; }

    public RunOutcome Add(string name, StepOutcome outcome)
    {
        _steps.Add((name, outcome));
        return this;
    }
}
