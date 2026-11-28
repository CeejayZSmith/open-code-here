using Och.Cli.Parsing;

namespace Och.Tests;

public sealed class CommandLineTests
{
    [Fact]
    public void NoArgs_DefaultsToRunCwd()
    {
        var cmd = Assert.IsType<Command.Run>(CommandLine.Parse([]));
        Assert.Equal(".", cmd.Directory);
        Assert.Equal("full", cmd.Template);
        Assert.False(cmd.DryRun);
    }

    [Fact]
    public void DirectoryOnly_Runs()
    {
        var cmd = Assert.IsType<Command.Run>(CommandLine.Parse(["/proj"]));
        Assert.Equal("/proj", cmd.Directory);
    }

    [Fact]
    public void TemplateAndExtraDirs_Parse()
    {
        var cmd = Assert.IsType<Command.Run>(
            CommandLine.Parse(["/proj", "--template", "unity", "-d", "/a", "-d", "/b"]));
        Assert.Equal("unity", cmd.Template);
        Assert.Equal(["/a", "/b"], cmd.ExtraDirectories);
    }

    [Fact]
    public void NewAndSession_AreMutuallyExclusive()
    {
        var cmd = Assert.IsType<Command.Invalid>(CommandLine.Parse(["--new", "--session", "x"]));
        Assert.Contains("mutually exclusive", cmd.Message);
    }

    [Fact]
    public void UnknownOption_IsInvalid()
    {
        Assert.IsType<Command.Invalid>(CommandLine.Parse(["--nope"]));
    }

    [Fact]
    public void MissingValueForFlag_IsInvalid()
    {
        Assert.IsType<Command.Invalid>(CommandLine.Parse(["-d"]));
    }

    [Fact]
    public void TwoDirectories_IsInvalid()
    {
        Assert.IsType<Command.Invalid>(CommandLine.Parse(["/a", "/b"]));
    }

    [Fact]
    public void VersionAndHelp_Recognized()
    {
        Assert.IsType<Command.Version>(CommandLine.Parse(["version"]));
        Assert.IsType<Command.Version>(CommandLine.Parse(["--version"]));
        Assert.IsType<Command.Help>(CommandLine.Parse(["help"]));
        Assert.IsType<Command.Help>(CommandLine.Parse(["--help"]));
    }

    [Fact]
    public void ConfigVariants_Parse()
    {
        var c = Assert.IsType<Command.Config>(CommandLine.Parse(["config"]));
        Assert.Equal(ConfigTarget.Config, c.Target);

        var t = Assert.IsType<Command.Config>(CommandLine.Parse(["config", "templates"]));
        Assert.Equal(ConfigTarget.Templates, t.Target);

        var tn = Assert.IsType<Command.Config>(CommandLine.Parse(["config", "templates", "unity"]));
        Assert.Equal("unity", tn.Argument);

        var f = Assert.IsType<Command.Config>(CommandLine.Parse(["config", "/some/file"]));
        Assert.Equal(ConfigTarget.File, f.Target);
    }

    [Fact]
    public void UninstallFlags_Parse()
    {
        var u = Assert.IsType<Command.Uninstall>(CommandLine.Parse(["uninstall", "--yes", "--volumes", "--purge"]));
        Assert.True(u.Yes);
        Assert.True(u.Volumes);
        Assert.True(u.Purge);
        Assert.Null(u.Directory);
    }

    [Fact]
    public void Uninstall_ParsesOptionalDirectory()
    {
        var u = Assert.IsType<Command.Uninstall>(CommandLine.Parse(["uninstall", "/proj", "--volumes"]));
        Assert.Equal("/proj", u.Directory);
        Assert.True(u.Volumes);
    }

    [Fact]
    public void Uninstall_RejectsUnknownFlag()
    {
        Assert.IsType<Command.Invalid>(CommandLine.Parse(["uninstall", "--bogus"]));
    }

    [Fact]
    public void Forget_ParsesDirectory()
    {
        var f = Assert.IsType<Command.Forget>(CommandLine.Parse(["forget", "/proj"]));
        Assert.Equal("/proj", f.Directory);
    }
}
