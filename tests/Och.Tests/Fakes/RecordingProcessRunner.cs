using Och.Application.Abstractions;
using Och.Application.Results;

namespace Och.Tests.Fakes;

/// <summary>
/// IProcessRunner that returns canned results matched by a substring of the argument list,
/// and records every call for assertions.
/// </summary>
public sealed class RecordingProcessRunner : IProcessRunner
{
    private readonly List<(string Match, ProcessResult Result)> _responses;

    public RecordingProcessRunner(params (string Match, ProcessResult Result)[] responses) =>
        _responses = responses.ToList();

    public RecordingProcessRunner() => _responses = new();

    public List<ProcessSpec> Calls { get; } = new();

    public Task<Result<ProcessResult>> RunAsync(ProcessSpec spec, CancellationToken ct = default)
    {
        Calls.Add(spec);
        var joined = string.Join(' ', spec.Arguments);
        foreach (var (match, result) in _responses)
        {
            if (matches(joined, match))
            {
                return Task.FromResult(Result<ProcessResult>.Ok(result));
            }
        }

        // Default: succeed with empty output.
        return Task.FromResult(Result<ProcessResult>.Ok(new ProcessResult(0, string.Empty, string.Empty)));

        static bool matches(string joined, string match)
        {
            var tokens = match.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return tokens.All(t => joined.Contains(t, StringComparison.Ordinal));
        }
    }
}
