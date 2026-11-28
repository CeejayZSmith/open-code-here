using Och.Core.Abstractions;

namespace Och.Cli;

public sealed record CommandContext(ICliWriter Out, ICliWriter Err, CancellationToken CancellationToken);

/// <summary>A command that deserves a class (any real use case).</summary>
public interface ICliCommand<in TArgs>
{
    ValueTask<int> ExecuteAsync(TArgs args, CommandContext context);
}
