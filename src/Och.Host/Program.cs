using System.Runtime.Versioning;
using Och.Cli;
using Och.Core.Abstractions;
using Och.Core.Config;
using Och.Core.OpenCode;
using Och.Core.Projects;
using Och.Host.Docker;
using Och.Host.Io;

[assembly: SupportedOSPlatform("linux")]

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
        .WithFlag("new", "start a fresh session")
        .WithFlag("dry-run", "print the docker command and exit")
        .WithHandler((parsed, context) =>
            new RunCommand(runner).ExecuteAsync(
                new RunArgs(parsed.Positional, parsed.IsSet("new"), parsed.IsSet("dry-run")),
                context)))
    .Add(VersionCommand.Create());

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    cancellation.Cancel();
    eventArgs.Cancel = true;
};

return await cli.RunAsync(args, new CommandContext(output, CliWriter.StdErr, cancellation.Token));
