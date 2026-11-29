using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>copy-template</c>.</summary>
public sealed record CopyTemplateArgs(string? Name, bool ToProject, string? ProjectDirectory);

/// <summary>Copies a built-in template into the user config, or the project, for editing.</summary>
public sealed class CopyTemplateCommand(OpenCodeRunner runner) : ICLICommand<CopyTemplateArgs>
{
    public ValueTask<int> ExecuteAsync(CopyTemplateArgs args, CommandContext context) =>
        ValueTask.FromResult(ExitCodes.Of(
            runner.CopyTemplate(args.Name, args.ToProject, args.ProjectDirectory),
            context.Err));
}
