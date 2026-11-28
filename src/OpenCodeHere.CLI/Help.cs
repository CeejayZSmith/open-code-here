using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.CLI;

/// <summary>Renders over-view and per-command help from the command table.</summary>
public static class Help
{
    /// <summary>The command list with the default command's options.</summary>
    public static void ShowOverview(CLIApplication app, ICLIWriter writer)
    {
        writer.WriteLine($"{app.Name} - {app.Description}");
        writer.WriteLine(string.Empty);

        if (app.Default is { } @default)
        {
            writer.WriteLine($"usage: {app.Name} [options]");
            ShowOptions(@default, writer);
            writer.WriteLine(string.Empty);
        }

        writer.WriteLine("commands:");
        foreach (var command in app.Commands)
        {
            var suffix = command.IsDefault ? "  (default)" : string.Empty;
            writer.WriteLine($"  {command.Name,-12} {command.Description}{suffix}");
        }

        writer.WriteLine(string.Empty);
        writer.WriteLine($"run '{app.Name} help <command>' for details on a command.");
    }

    /// <summary>Detailed usage for one command.</summary>
    public static void ShowCommand(CLIApplication app, CommandBuilder command, ICLIWriter writer)
    {
        writer.WriteLine($"usage: {app.Name} {command.Usage()}");
        writer.WriteLine(string.Empty);
        writer.WriteLine($"  {command.Description}");
        if (command.Options.Count > 0)
        {
            writer.WriteLine(string.Empty);
            ShowOptions(command, writer);
        }
    }

    private static void ShowOptions(CommandBuilder command, ICLIWriter writer)
    {
        foreach (var (name, text) in command.Options)
        {
            var label = command.TakesValue(name) ? $"--{name} VALUE" : $"--{name}";
            writer.WriteLine($"  {label,-26} {text}");
        }
    }
}
