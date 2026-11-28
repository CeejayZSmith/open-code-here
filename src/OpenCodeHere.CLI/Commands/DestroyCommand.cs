using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>destroy</c>.</summary>
public sealed record DestroyArgs(string? ProjectDirectory, bool RemoveVolumes);

/// <summary>Removes a project's container, and optionally its volume.</summary>
public sealed class DestroyCommand(OpenCodeRunner runner) : ICLICommand<DestroyArgs>
{
    public async ValueTask<int> ExecuteAsync(DestroyArgs args, CommandContext context)
    {
        var result = await runner.DestroyAsync(args.ProjectDirectory, args.RemoveVolumes, context.CancellationToken);
        return ExitCodes.Of(result, context.Err);
    }
}
