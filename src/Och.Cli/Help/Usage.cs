using System.Reflection;

namespace Och.Cli.Help;

/// <summary>--help / --version text. Kept in one place so tests can snapshot it.</summary>
public static class Usage
{
    public const string ProgramName = "och";

    public static string Version => typeof(Usage).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "0.0.0";

    public static string HelpText => $$"""
        {{ProgramName}} — run opencode in Docker against a project directory

        USAGE:
          {{ProgramName}} [DIR] [options]                run (cwd if omitted)
          {{ProgramName}} <command> [args]

        RUN OPTIONS:
          -d, --dir <DIR>        extra directory, mounted read-only at /workspace/external/<name>
          -t, --template <NAME>  template to use (default: full)
              --new              start a fresh opencode session (ignore lastSession)
              --session <ID>     resume a specific opencode session
              --fresh            ignore and rewrite stored state (clears resume pointer)
              --no-pull          do not pull the image if missing
              --dry-run          print the resolved docker commands and exit

        COMMANDS:
          config               edit ~/.config/och/opencode.json in $EDITOR
          config templates     print the template folder path(s)
          config templates NAME  open a template folder
          config FILE          open a specific file
          forget [DIR]         delete stored state for the project
          doctor [DIR]         check the project is contained in Docker (changes nothing)
          install [--prefix DIR] [--modify-path]  seed config/templates; optionally add to PATH
          uninstall            remove the binary (see --volumes, --purge)
          uninstall [DIR] --volumes  remove Docker resources for one project only
          version              print version
          help                 print this help

        EXIT CODES:
          0 ok   1 error   2 usage   3 missing dependency (docker)

        EXAMPLES:
          {{ProgramName}}                       run opencode in the current directory
          {{ProgramName}} ~/proj -d ~/shared     add a read-only external dir
          {{ProgramName}} --template unity ~/game
          {{ProgramName}} --new                 start a fresh session
        """;
}
