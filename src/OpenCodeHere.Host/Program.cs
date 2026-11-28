using OpenCodeHere.Cli;
using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.OpenCode;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Host.Docker;
using OpenCodeHere.Host.Io;

if (!OperatingSystem.IsLinux())
{
    Console.Error.WriteLine("och is only supported on Linux.");
    return CliApplication.Error;
}

var fileSystem = new PhysicalFileSystem();
var environment = new HostEnvironment();
IContainerRuntime runtime = new DockerContainerRuntime();
var output = CliWriter.Stdout;

var runner = new OpenCodeRunner(
    new JsonProjectStore(fileSystem),
    new JsonConfigStore(environment, fileSystem),
    runtime,
    environment,
    fileSystem,
    output);

var cli = CliApplication.Create("och", "open-code-here: opencode in a per-project container")
    .Add(CommandBuilder.Create("run", "Run opencode for a project")
        .AsDefault()
        .WithArgument("project directory (default: current)")
        .WithFlag("dry-run", "print the docker command and exit")
        .WithHandler((parsed, context) =>
            new RunCommand(runner).ExecuteAsync(new RunArgs(parsed.Positional, parsed.IsSet("dry-run")), context)))
    .Add(CommandBuilder.Create("init", "Initialize a project directory")
        .WithArgument("project directory (default: current)")
        .WithHandler((parsed, context) =>
            new InitCommand(runner).ExecuteAsync(new InitArgs(parsed.Positional), context)))
    .Add(VersionCommand.Create());

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    cancellation.Cancel();
    eventArgs.Cancel = true;
};

return await cli.RunAsync(args, new CommandContext(output, CliWriter.StdErr, cancellation.Token));
