using OpenCodeHere.CLI;

namespace OpenCodeHere.Tests;

public sealed class CliApplicationTests
{
    private sealed record Parsed(string? ProjectDirectory, string? Template, bool DryRun);

    private static CLIApplication App(List<Parsed> runs) =>
        CLIApplication.Create("och", "test")
            .Add(CommandBuilder.Create("run", "Run")
                .AsDefault()
                .WithOption("project-directory", "project directory")
                .WithOption("template", "template")
                .WithFlag("dry-run", "dry run")
                .WithHandler((parsed, _) =>
                {
                    runs.Add(new Parsed(parsed.Get("project-directory"), parsed.Get("template"), parsed.IsSet("dry-run")));
                    return ValueTask.FromResult(CLIApplication.Success);
                }));

    private static async Task<(int Code, TestCLIWriter Writer, List<Parsed> Runs)> Run(params string[] args)
    {
        var runs = new List<Parsed>();
        var writer = new TestCLIWriter();
        var code = await App(runs).RunAsync(args, new CommandContext(writer, writer, CancellationToken.None));
        return (code, writer, runs);
    }

    [Fact]
    public async Task NoArguments_RoutesToDefaultWithNoDirectory()
    {
        var (code, _, runs) = await Run();

        Assert.Equal(0, code);
        Assert.Equal(new Parsed(null, null, false), Assert.Single(runs));
    }

    [Fact]
    public async Task ProjectDirectoryOption_IsRead()
    {
        var (_, _, runs) = await Run("--project-directory", "/code/project");

        Assert.Equal("/code/project", Assert.Single(runs).ProjectDirectory);
    }

    [Fact]
    public async Task Options_BeforeEachOther_AreParsed()
    {
        var (_, _, runs) = await Run("--template", "unity", "--dry-run", "--project-directory", "/code/project");

        Assert.Equal(new Parsed("/code/project", "unity", true), Assert.Single(runs));
    }

    [Fact]
    public async Task OptionWithoutValue_IsUsageError()
    {
        var (code, writer, runs) = await Run("--project-directory");

        Assert.Equal(CLIApplication.UsageError, code);
        Assert.Empty(runs);
        Assert.Contains("requires a value", writer.Err.ToString());
    }

    [Fact]
    public async Task UnknownOption_IsUsageError()
    {
        var (code, writer, runs) = await Run("--nope");

        Assert.Equal(CLIApplication.UsageError, code);
        Assert.Empty(runs);
        Assert.Contains("--nope", writer.Err.ToString());
    }

    [Fact]
    public async Task BareWord_IsNotADirectory()
    {
        var (code, writer, runs) = await Run("/code/project");

        Assert.Equal(CLIApplication.UsageError, code);
        Assert.Empty(runs);
        Assert.Contains("--project-directory", writer.Err.ToString());
    }

    [Fact]
    public async Task Help_ListsDefaultCommandOptions()
    {
        var (code, writer, _) = await Run("help");

        Assert.Equal(0, code);
        Assert.Contains("--project-directory VALUE", writer.Out.ToString());
        Assert.Contains("--dry-run", writer.Out.ToString());
        Assert.Contains("run", writer.Out.ToString());
    }

    [Fact]
    public async Task HelpForCommand_ShowsThatCommandsUsage()
    {
        var (code, writer, _) = await Run("help", "run");

        Assert.Equal(0, code);
        Assert.Contains("usage: och run", writer.Out.ToString());
        Assert.Contains("Run", writer.Out.ToString());
    }

    [Fact]
    public async Task HelpForUnknownCommand_IsUsageError()
    {
        var (code, writer, _) = await Run("help", "nope");

        Assert.Equal(CLIApplication.UsageError, code);
        Assert.Contains("nope", writer.Err.ToString());
    }

    [Fact]
    public async Task DoubleDashHelp_ShowsOverview()
    {
        var (code, writer, _) = await Run("--help");

        Assert.Equal(0, code);
        Assert.Contains("commands:", writer.Out.ToString());
    }

    private sealed record CopyParsed(string? Name, bool ToProject, string? ProjectDirectory);

    [Fact]
    public async Task CopyTemplate_ParsesToProjectAndDirectory()
    {
        var seen = new List<CopyParsed>();
        var app = CLIApplication.Create("och", "test")
            .Add(CommandBuilder.Create("copy-template", "Copy")
                .WithOption("project-directory", "project directory")
                .WithFlag("to-project", "copy into the project")
                .WithArgument("built-in template name")
                .WithHandler((parsed, _) =>
                {
                    seen.Add(new CopyParsed(parsed.Positional, parsed.IsSet("to-project"), parsed.Get("project-directory")));
                    return ValueTask.FromResult(CLIApplication.Success);
                }));
        var writer = new TestCLIWriter();

        var code = await app.RunAsync(
            ["copy-template", "dotnet", "--to-project", "--project-directory", "/p"],
            new CommandContext(writer, writer, CancellationToken.None));

        Assert.Equal(0, code);
        Assert.Equal(new CopyParsed("dotnet", true, "/p"), Assert.Single(seen));
    }
}
