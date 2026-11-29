using OpenCodeHere.CLI;
using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.OpenCode;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Templates;
using OpenCodeHere.Application.Docker;
using OpenCodeHere.Application.IO;

if (!OperatingSystem.IsLinux())
{
    Console.Error.WriteLine("och is only supported on Linux.");
    return CLIApplication.Error;
}

var fileSystem = new PhysicalFileSystem();
var environment = new HostEnvironment();
var paths = new OchPaths(environment);
IContainerRuntime runtime = new DockerContainerRuntime();
var output = CLIWriter.Stdout;

BuiltInTemplates.Install(paths, fileSystem);

var runner = new OpenCodeRunner(
    new JsonProjectStore(fileSystem),
    new JsonConfigStore(paths, fileSystem),
    runtime,
    new JsonTemplateStore(paths, fileSystem),
    new DockerImageBuilder(output),
    new ConsoleConfirmation(),
    environment,
    fileSystem,
    output);

var cli = CLIApplication.Create("och", "open-code-here: opencode in a per-project container")
    .Add(CommandBuilder.Create("run", "Run opencode for a project")
        .AsDefault()
        .WithOption("project-directory", "project directory (default: current)")
        .WithOption("template", "named template (built-in or user); not allowed when och-template/ exists")
        .WithFlag("allow-template-switch", "switch templates without prompting")
        .WithFlag("dry-run", "print the docker command and exit")
        .WithHandler((parsed, context) =>
            new RunCommand(runner).ExecuteAsync(
                new RunArgs(parsed.Get("project-directory"), parsed.Get("template"), parsed.IsSet("allow-template-switch"), parsed.IsSet("dry-run")),
                context)))
    .Add(CommandBuilder.Create("rebuild", "Rebuild the template image and container, then run")
        .WithOption("project-directory", "project directory (default: current)")
        .WithOption("template", "named template (built-in or user); not allowed when och-template/ exists")
        .WithFlag("allow-template-switch", "switch templates without prompting")
        .WithFlag("dry-run", "print the docker command and exit")
        .WithHandler((parsed, context) =>
            new RebuildCommand(runner).ExecuteAsync(
                new RebuildArgs(parsed.Get("project-directory"), parsed.Get("template"), parsed.IsSet("allow-template-switch"), parsed.IsSet("dry-run")),
                context)))
    .Add(CommandBuilder.Create("init", "Initialize a project directory")
        .WithOption("project-directory", "project directory (default: current)")
        .WithOption("template", "named template (built-in or user); not allowed when och-template/ exists")
        .WithOption("additional-directory", "host directory to mount read-only")
        .WithHandler((parsed, context) =>
            new InitCommand(runner).ExecuteAsync(
                new InitArgs(
                    parsed.Get("project-directory"),
                    parsed.Get("template"),
                    parsed.Get("additional-directory")),
                context)))
    .Add(CommandBuilder.Create("add-additional-directory", "Add a read-only host directory to an existing project")
        .WithAlias("add-directory")
        .WithOption("project-directory", "project directory (default: current)")
        .WithArgument("host directory to mount read-only")
        .WithHandler((parsed, context) =>
            new AddAdditionalDirectoryCommand(runner).ExecuteAsync(
                new AddAdditionalDirectoryArgs(parsed.Get("project-directory"), parsed.Positional),
                context)))
    .Add(CommandBuilder.Create("copy-template", "Copy a built-in template for editing (user config, or the project with --to-project)")
        .WithOption("project-directory", "project directory (default: current)")
        .WithFlag("to-project", "copy into the project's committed och-template/")
        .WithArgument("built-in template name")
        .WithHandler((parsed, context) =>
            new CopyTemplateCommand(runner).ExecuteAsync(
                new CopyTemplateArgs(parsed.Positional, parsed.IsSet("to-project"), parsed.Get("project-directory")),
                context)))
    .Add(CommandBuilder.Create("exec", "Run a command inside the project's container")
        .WithOption("project-directory", "project directory (default: current)")
        .WithArgument("command (pass after --)")
        .WithHandler((parsed, context) =>
            new ExecCommand(runner).ExecuteAsync(
                new ExecArgs(
                    parsed.Get("project-directory"),
                    parsed.Rest.Count > 0 ? parsed.Rest : parsed.Positional is null ? [] : [parsed.Positional]),
                context)))
    .Add(CommandBuilder.Create("info", "Show the project's container, volume, and image")
        .WithOption("project-directory", "project directory (default: current)")
        .WithHandler((parsed, context) =>
            new InfoCommand(runner).ExecuteAsync(new InfoArgs(parsed.Get("project-directory")), context)))
    .Add(CommandBuilder.Create("destroy", "Remove the project's container")
        .WithOption("project-directory", "project directory (default: current)")
        .WithFlag("volumes", "also remove the project volume (deletes opencode data)")
        .WithHandler((parsed, context) =>
            new DestroyCommand(runner).ExecuteAsync(
                new DestroyArgs(parsed.Get("project-directory"), parsed.IsSet("volumes")), context)))
    .Add(VersionCommand.Create());

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    cancellation.Cancel();
    eventArgs.Cancel = true;
};

return await cli.RunAsync(args, new CommandContext(output, CLIWriter.StdErr, cancellation.Token));
