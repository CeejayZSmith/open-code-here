namespace OpenCodeHere.Core.Abstractions;

/// <summary>Abstracts stdout/stderr so use cases stay pure and testable.</summary>
public interface ICliWriter
{
    void WriteLine(string text);

    void WriteError(string text);
}
