using System.Text.Json;
using System.Text.Json.Serialization;
using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;

namespace Och.Application.Sessions;

/// <summary>
/// Captures the most recent opencode session id after a run so the next run can resume it.
/// Runs <c>opencode session list --max-count 1 --format json</c> inside a one-shot container
/// sharing the run's volumes/env, then parses the id.
/// </summary>
public sealed class SessionCapture
{
    private readonly IContainerRuntime _runtime;

    public SessionCapture(IContainerRuntime runtime) => _runtime = runtime;

    public async Task<Result<string?>> CaptureAsync(ContainerRunSpec baseSpec, CancellationToken ct = default)
    {
        var spec = baseSpec with
        {
            Command = ["opencode", "session", "list", "--max-count", "1", "--format", "json"],
            Interactive = false,
        };

        var result = await _runtime.CaptureAsync(spec, ct);
        if (result.IsFailure)
        {
            return Result<string?>.Fail(result.Error!, result.FailureKind);
        }

        return Result<string?>.Ok(ParseSessionId(result.Value));
    }

    /// <summary>Extract the id from opencode's session-list JSON (array of {id} objects).</summary>
    public static string? ParseSessionId(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var sessions = JsonSerializer.Deserialize(json, SessionJsonContext.Default.ListSessionSummary);
            return sessions is { Count: > 0 } ? sessions[0].Id : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed record SessionSummary
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }
}

[JsonSerializable(typeof(List<SessionSummary>))]
internal sealed partial class SessionJsonContext : JsonSerializerContext;
