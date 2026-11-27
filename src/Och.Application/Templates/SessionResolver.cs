using Och.Application.Models;
using Och.Application.Services;

namespace Och.Application.Templates;

/// <summary>
/// Result of deciding which session a run should attach to.
/// </summary>
public sealed record ResolvedSession(bool IsNew, string? SessionId)
{
    public static readonly ResolvedSession New = new(true, null);
}

/// <summary>
/// Implements the resume rules from PLAN §7:
/// <list type="bullet">
/// <item><c>--session ID</c> always wins.</item>
/// <item><c>--new</c> always starts fresh.</item>
/// <item>Otherwise resume <c>state.LastSession</c> when present.</item>
/// <item>Otherwise start fresh.</item>
/// </list>
/// Whether a stored id still exists inside the container is verified later (T6.3).
/// </summary>
public static class SessionResolver
{
    public static ResolvedSession Resolve(ProjectState? state, RunOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.SessionId))
        {
            return new ResolvedSession(IsNew: false, options.SessionId);
        }

        if (options.NewSession)
        {
            return ResolvedSession.New;
        }

        if (!string.IsNullOrWhiteSpace(state?.LastSession))
        {
            return new ResolvedSession(IsNew: false, state!.LastSession);
        }

        return ResolvedSession.New;
    }
}
