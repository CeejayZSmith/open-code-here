namespace OpenCodeHere.Cli;

public static class VersionCommand
{
    public static CommandBuilder Create() =>
        CommandBuilder.Create("version", "Print version")
            .WithHandler((_, context) =>
            {
                context.Out.WriteLine(typeof(VersionCommand).Assembly.GetName().Version?.ToString() ?? "0.0.0");
                return ValueTask.FromResult(CliApplication.Success);
            });
}
