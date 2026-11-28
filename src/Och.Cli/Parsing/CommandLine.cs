namespace Och.Cli.Parsing;

/// <summary>
/// Hand-rolled argv parser (AOT-safe, deterministic). Returns a typed <see cref="Command"/>
/// or <see cref="Command.Invalid"/>. Global flags may appear before or after the dir.
/// </summary>
public static class CommandLine
{
    public static Command Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
        {
            return new Command.Run(".", [], "full", null, false, false, false, false);
        }

        var first = args[0];
        if (first is "-h" or "--help" or "help")
        {
            return new Command.Help();
        }

        if (first is "-v" or "--version" or "version")
        {
            return new Command.Version();
        }

        return first switch
        {
            "install" => ParseInstall(args.Skip(1).ToList()),
            "uninstall" => ParseUninstall(args.Skip(1).ToList()),
            "config" => ParseConfig(args.Skip(1).ToList()),
            "forget" => ParseForget(args.Skip(1).ToList()),
            "doctor" => ParseDoctor(args.Skip(1).ToList()),
            _ => ParseRun(args is List<string> l ? l : args.ToList()),
        };
    }

    private static Command ParseRun(List<string> args)
    {
        var dir = ".";
        var extra = new List<string>();
        var template = "full";
        string? session = null;
        var newSession = false;
        var fresh = false;
        var noPull = false;
        var dryRun = false;
        var sawDir = false;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-d" or "--dir":
                    if (!TryTake(args, ++i, out var d))
                    {
                        return new Command.Invalid($"'{arg}' requires a directory.");
                    }

                    extra.Add(d);
                    break;
                case "--template" or "-t":
                    if (!TryTake(args, ++i, out var t))
                    {
                        return new Command.Invalid($"'{arg}' requires a template name.");
                    }

                    template = t;
                    break;
                case "--session":
                    if (!TryTake(args, ++i, out var s))
                    {
                        return new Command.Invalid("'--session' requires a session id.");
                    }

                    session = s;
                    break;
                case "--new":
                    newSession = true;
                    break;
                case "--fresh":
                    fresh = true;
                    break;
                case "--no-pull":
                    noPull = true;
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        return new Command.Invalid($"unknown option '{arg}'.");
                    }

                    if (sawDir)
                    {
                        return new Command.Invalid($"unexpected argument '{arg}' (directory already set).");
                    }

                    dir = arg;
                    sawDir = true;
                    break;
            }
        }

        if (newSession && session is not null)
        {
            return new Command.Invalid("--new and --session are mutually exclusive.");
        }

        return new Command.Run(dir, extra, template, session, newSession, fresh, noPull, dryRun);
    }

    private static Command ParseInstall(List<string> args)
    {
        string? prefix = null;
        var modifyPath = false;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--prefix":
                    if (!TryTake(args, ++i, out var p))
                    {
                        return new Command.Invalid("'--prefix' requires a path.");
                    }

                    prefix = p;
                    break;
                case "--modify-path":
                    modifyPath = true;
                    break;
                default:
                    return new Command.Invalid($"unknown argument '{args[i]}' for install.");
            }
        }

        return new Command.Install(prefix, modifyPath);
    }

    private static Command ParseUninstall(List<string> args)
    {
        var yes = false;
        var volumes = false;
        var purge = false;
        string? directory = null;
        foreach (var arg in args)
        {
            switch (arg)
            {
                case "--yes" or "-y":
                    yes = true;
                    break;
                case "--volumes":
                    volumes = true;
                    break;
                case "--purge":
                    purge = true;
                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        return new Command.Invalid($"unknown argument '{arg}' for uninstall.");
                    }

                    // och uninstall [DIR] --volumes: remove only that project's resources.
                    directory = arg;
                    break;
            }
        }

        return new Command.Uninstall(yes, volumes, purge, directory);
    }

    private static Command ParseConfig(List<string> args)
    {
        if (args.Count == 0)
        {
            return new Command.Config(ConfigTarget.Config, null);
        }

        if (args[0] == "templates")
        {
            return new Command.Config(ConfigTarget.Templates, args.Count > 1 ? args[1] : null);
        }

        if (args.Count > 1)
        {
            return new Command.Invalid($"unexpected argument '{args[1]}' for config.");
        }

        return new Command.Config(ConfigTarget.File, args[0]);
    }

    private static Command ParseForget(List<string> args)
    {
        if (args.Count > 1)
        {
            return new Command.Invalid("forget takes at most one directory.");
        }

        return new Command.Forget(args.Count == 1 ? args[0] : ".");
    }

    private static Command ParseDoctor(List<string> args)
    {
        string? directory = null;
        string? template = null;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "-t" or "--template":
                    if (!TryTake(args, ++i, out var t))
                    {
                        return new Command.Invalid($"'{args[i - 1]}' requires a template name.");
                    }

                    template = t;
                    break;
                default:
                    if (args[i].StartsWith('-'))
                    {
                        return new Command.Invalid($"unknown argument '{args[i]}' for doctor.");
                    }

                    if (directory is not null)
                    {
                        return new Command.Invalid("doctor takes at most one directory.");
                    }

                    directory = args[i];
                    break;
            }
        }

        return new Command.Doctor(directory ?? ".", template);
    }

    private static bool TryTake(List<string> args, int index, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
    {
        if (index < args.Count && !args[index].StartsWith('-'))
        {
            value = args[index];
            return true;
        }

        value = null;
        return false;
    }
}
