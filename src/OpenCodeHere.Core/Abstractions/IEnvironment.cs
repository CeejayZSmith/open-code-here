namespace OpenCodeHere.Core.Abstractions;

/// <summary>The host context a run depends on: identity, environment, and paths.</summary>
public interface IEnvironment
{
    string CurrentDirectory { get; }

    string? GetVariable(string name);

    int Uid { get; }

    int Gid { get; }
}
