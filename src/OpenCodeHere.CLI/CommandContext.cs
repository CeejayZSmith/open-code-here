using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.CLI;

public sealed record CommandContext(ICLIWriter Out, ICLIWriter Err, CancellationToken CancellationToken);

/// <summary>A command that deserves a class (any real use case).</summary>
public interface ICLICommand<in TArgs>
{
    ValueTask<int> ExecuteAsync(TArgs args, CommandContext context);
}
