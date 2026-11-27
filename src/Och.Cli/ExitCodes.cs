namespace Och.Cli;

/// <summary>Process exit codes (PLAN §10).</summary>
public static class ExitCodes
{
    public const int Ok = 0;
    public const int Generic = 1;
    public const int Usage = 2;
    public const int MissingDependency = 3;
}
