using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Results;

namespace OpenCodeHere.CLI;

/// <summary>Maps a <see cref="Result{T}"/> to an exit code, reporting the failure to stderr.</summary>
public static class ExitCodes
{
    public static int Of(Result<int> result, ICLIWriter error)
    {
        if (result.IsSuccess)
        {
            return result.Value == 0 ? CLIApplication.Success : CLIApplication.Error;
        }

        var failure = result.Failure!.Value;
        if (failure.Message.Length > 0)
        {
            error.WriteError(Format(failure));
        }

        return failure.Kind switch
        {
            FailureKind.Usage => CLIApplication.UsageError,
            FailureKind.MissingDependency => CLIApplication.MissingDependency,
            FailureKind.NotInitialized => CLIApplication.NotInitialized,
            _ => CLIApplication.Error,
        };
    }

    /// <summary>Fatal errors read like git's: a <c>fatal:</c> first line, then a plain hint.</summary>
    private static string Format(Failure failure)
    {
        if (failure.Kind != FailureKind.NotInitialized)
        {
            return failure.Message;
        }

        var lines = failure.Message.Split(Environment.NewLine);
        return $"fatal: {lines[0]}{string.Concat(lines.Skip(1).Select(l => Environment.NewLine + l))}";
    }
}
