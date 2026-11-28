using Och.Core.Projects;

namespace Och.Core.Sessions;

/// <summary>Picks the session to resume: an explicit one wins, then the stored one.</summary>
public static class SessionResolver
{
    public static string? Resolve(string? explicitSession, ProjectState state, bool newSession)
    {
        if (newSession)
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(explicitSession) ? state.LastSession : explicitSession;
    }
}
