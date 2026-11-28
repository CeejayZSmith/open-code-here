using OpenCodeHere.Cli;

namespace OpenCodeHere.Tests;

public sealed class CliApplicationTests
{
    private sealed record Parsed(string? ProjectDirectory, string? Template, bool DryRun);

    private static CliApplication App(List<Parsed> runs) =>
        CliApplication.Create("och", "test")
            .Add(CommandBuilder.Create("run", "Run")
                .AsDefault()
                .WithArgument("directory")
                .WithOption("template", "template")
                .WithFlag("dry-run", "dry run")
                .WithHandler((parsed, _) =>
                {
                    runs.Add(new Parsed(parsed.Positional, parsed.Get("template"), parsed.IsSet("dry-run")));
                    return ValueTask.FromResult(CliApplication.Success);
                }));

    private static async Task<(int Code, TestCliWriter Writer, List<Parsed> Runs)> Run(params string[] args)
    {
        var runs = new List<Parsed>();
        var writer = new TestCliWriter();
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
    public async Task DirectoryOnly_RoutesToDefault()
    {
        var (_, _, runs) = await Run("/code/project");

        Assert.Equal("/code/project", Assert.Single(runs).ProjectDirectory);
    }

    [Fact]
    public async Task Flags_BeforeDirectory_AreParsed()
    {
        var (_, _, runs) = await Run("--dry-run", "/code/project");

        Assert.Equal(new Parsed("/code/project", null, true), Assert.Single(runs));
    }

    [Fact]
    public async Task UnknownOption_IsUsageError()
    {
        var (code, writer, runs) = await Run("--nope");

        Assert.Equal(CliApplication.UsageError, code);
        Assert.Empty(runs);
        Assert.Contains("--nope", writer.Err.ToString());
    }

    [Fact]
    public async Task UnknownWord_IsTreatedAsDirectoryForDefaultCommand()
    {
        var (code, _, runs) = await Run("frobnicate");

        Assert.Equal(0, code);
        Assert.Equal("frobnicate", Assert.Single(runs).ProjectDirectory);
    }

    [Fact]
    public async Task DoubleDash_TreatsNextTokenAsDirectory()
    {
        var (_, _, runs) = await Run("--", "--not-a-flag");

        Assert.Equal("--not-a-flag", Assert.Single(runs).ProjectDirectory);
    }

    [Fact]
    public async Task Help_ListsDefaultCommandFlags()
    {
        var (code, writer, _) = await Run("help");

        Assert.Equal(0, code);
        Assert.Contains("--dry-run", writer.Out.ToString());
        Assert.Contains("run", writer.Out.ToString());
    }
}
