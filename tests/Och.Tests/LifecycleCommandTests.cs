using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Cli;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class LifecycleCommandTests
{
    private static (CliRunner runner, FakeFileSystem fs, FakeStateStore state, FakeEditor editor) Create(string? readLine = null)
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var config = new StubConfigStore(fs);
        var state = new FakeStateStore();
        var editor = new FakeEditor();
        var runner = new CliRunner(
            fs, config, state,
            new StringWriter(), new StringWriter(),
            editor: editor,
            readLine: () => readLine);
        return (runner, fs, state, editor);
    }

    [Fact]
    public void Uninstall_Default_NothingToRemoveIsOk()
    {
        var (runner, _, _, _) = Create();
        Assert.Equal(ExitCodes.Ok, runner.Run(["uninstall"]));
    }

    [Fact]
    public void Uninstall_Purge_WithoutYes_AbortsWhenDeclined()
    {
        var (runner, _, _, _) = Create(readLine: "n");
        Assert.Equal(ExitCodes.Generic, runner.Run(["uninstall", "--purge"]));
    }

    [Fact]
    public void Uninstall_Purge_WithYes_RemovesConfig()
    {
        var (runner, fs, _, _) = Create();
        fs.AddFile(Path.Combine(fs.ConfigDirectory, "opencode.json"), "{}");

        Assert.Equal(ExitCodes.Ok, runner.Run(["uninstall", "--purge", "--yes"]));
    }

    [Fact]
    public void Uninstall_Twice_IsCleanTheSecondTime()
    {
        var (runner, fs, _, _) = Create();
        fs.AddFile(Path.Combine(fs.ConfigDirectory, "opencode.json"), "{}");

        Assert.Equal(ExitCodes.Ok, runner.Run(["uninstall", "--purge", "--yes"]));
        Assert.Equal(ExitCodes.Ok, runner.Run(["uninstall", "--purge", "--yes"]));
    }

    [Fact]
    public void Uninstall_Volumes_ForProject_ScopesRemovalToThatProject()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var runtime = new RecordingContainerRuntime();
        var runner = new CliRunner(
            fs, new StubConfigStore(fs), new FakeStateStore(),
            new StringWriter(), new StringWriter(),
            runtime: runtime,
            readLine: () => "y");

        Assert.Equal(ExitCodes.Ok, runner.Run(["uninstall", "/proj", "--volumes"]));

        var labels = Assert.Single(runtime.RemoveLabels);
        Assert.Equal("true", labels[RunProject.ManagedLabel]);
        Assert.Equal(ProjectIdentity.Hash("/proj"), labels[RunProject.ProjectLabel]);
    }

    [Fact]
    public void Uninstall_Volumes_WithoutProject_RemovesAllOchResources()
    {
        var fs = new FakeFileSystem();
        var runtime = new RecordingContainerRuntime();
        var runner = new CliRunner(
            fs, new StubConfigStore(fs), new FakeStateStore(),
            new StringWriter(), new StringWriter(),
            runtime: runtime,
            readLine: () => "y");

        Assert.Equal(ExitCodes.Ok, runner.Run(["uninstall", "--volumes"]));

        var labels = Assert.Single(runtime.RemoveLabels);
        Assert.Equal("true", labels[RunProject.ManagedLabel]);
        Assert.False(labels.ContainsKey(RunProject.ProjectLabel));
    }

    [Fact]
    public void Forget_RemovesStateDirectory()
    {
        var (runner, _, state, _) = Create();
        state.Set("/proj", new ProjectState { Template = "full", ProjectDir = "/proj", ContainerName = "och-x" });

        Assert.Equal(ExitCodes.Ok, runner.Run(["forget", "/proj"]));
        Assert.Null(state.Load("/proj").Value);
    }

    [Fact]
    public void Config_OpensOpenCodeConfig()
    {
        var (runner, fs, _, editor) = Create();

        Assert.Equal(ExitCodes.Ok, runner.Run(["config"]));
        Assert.Equal(Path.Combine(fs.ConfigDirectory, "opencode.json"), editor.LastFile);
    }

    [Fact]
    public void Config_Templates_Listed()
    {
        var (runner, fs, _, _) = Create();
        fs.AddDirectory(Path.Combine(fs.ConfigDirectory, "templates", "full"));
        fs.AddDirectory(Path.Combine(fs.ConfigDirectory, "templates", "unity"));

        Assert.Equal(ExitCodes.Ok, runner.Run(["config", "templates"]));
    }

    [Fact]
    public void Config_TemplateByName_OpensFolder()
    {
        var (runner, fs, _, editor) = Create();
        var folder = Path.Combine(fs.ConfigDirectory, "templates", "unity");
        fs.AddDirectory(folder);

        Assert.Equal(ExitCodes.Ok, runner.Run(["config", "templates", "unity"]));
        Assert.Equal(folder, editor.LastDirectory);
    }
}

public sealed class FakeEditor : Och.Application.Abstractions.IEditor
{
    public string? LastFile { get; private set; }
    public string? LastDirectory { get; private set; }

    public Och.Application.Results.Result<Och.Application.Abstractions.Unit> OpenFile(string path)
    {
        LastFile = path;
        return Och.Application.Results.Result<Och.Application.Abstractions.Unit>.Ok(default);
    }

    public Och.Application.Results.Result<Och.Application.Abstractions.Unit> OpenDirectory(string path)
    {
        LastDirectory = path;
        return Och.Application.Results.Result<Och.Application.Abstractions.Unit>.Ok(default);
    }
}
