namespace OpenCodeHere.Cli;

/// <summary>Raised for invalid input; mapped to exit code 2.</summary>
public sealed class UsageException(string message) : Exception(message);
