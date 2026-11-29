using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>add-additional-directory</c>.</summary>
public sealed record AddAdditionalDirectoryArgs(string? ProjectDirectory, string? Directory);

/// <summary>Adds a read-only host directory to an existing project.</summary>
public sealed class AddAdditionalDirectoryCommand(OpenCodeRunner runner)
    : ICLICommand<AddAdditionalDirectoryArgs>
{
    public ValueTask<int> ExecuteAsync(AddAdditionalDirectoryArgs args, CommandContext context) =>
        ValueTask.FromResult(ExitCodes.Of(
            runner.AddAdditionalDirectory(args.ProjectDirectory, args.Directory), context.Err));
}
