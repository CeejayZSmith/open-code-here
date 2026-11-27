using System.Runtime.Versioning;
using Och.Cli;
using Och.Infrastructure.Docker;
using Och.Infrastructure.Io;
using Och.Infrastructure.Process;

[assembly: SupportedOSPlatform("linux")]

var fs = new PhysicalFileSystem();
var config = new JsonConfigStore(fs);
var state = new JsonStateStore(fs);
var processRunner = new ProcessRunner();
var runtime = new DockerContainerRuntime(processRunner);
var images = new DockerImageRegistry(processRunner, fs);

var runner = new CliRunner(
    fs,
    config,
    state,
    editor: new EditorLauncher(),
    runtime: runtime,
    images: images)
{
    Uid = UserIds.Uid,
    Gid = UserIds.Gid,
};

return runner.Run(args);
