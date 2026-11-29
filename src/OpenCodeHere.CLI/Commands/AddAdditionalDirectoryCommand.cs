using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>add-additional-directory</c>.</summary>
public sealed record AddAdditionalDirectoryArgs(
    string? ProjectDirectory,
    IReadOnlyList<string> Directories);

/// <summary>Adds read-only host directories to an existing project.</summary>
public sealed class AddAdditionalDirectoryCommand(OpenCodeRunner runner)
    : ICLICommand<AddAdditionalDirectoryArgs>
{
    public ValueTask<int> ExecuteAsync(AddAdditionalDirectoryArgs args, CommandContext context) =>
        ValueTask.FromResult(ExitCodes.Of(
            runner.AddAdditionalDirectories(args.ProjectDirectory, args.Directories), context.Err));
}
