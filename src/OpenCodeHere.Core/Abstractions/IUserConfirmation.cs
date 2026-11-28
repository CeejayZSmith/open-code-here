using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Core.Abstractions;

/// <summary>Asks the user to confirm an action, so use cases stay testable.</summary>
public interface IUserConfirmation
{
    /// <summary>
    /// Asks <paramref name="question"/> and returns whether the user agreed. Fails with a
    /// usage error when the user cannot be asked (no interactive terminal).
    /// </summary>
    Result<bool> Confirm(string question);
}
