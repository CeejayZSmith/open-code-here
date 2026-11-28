using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Cli;

/// <summary>Maps a <see cref="Result{T}"/> to an exit code, reporting the failure to stderr.</summary>
public static class ExitCodes
{
    public static int Of(Result<int> result, ICliWriter error)
    {
        if (result.IsSuccess)
        {
            return result.Value == 0 ? CliApplication.Success : CliApplication.Error;
        }

        var failure = result.Failure!.Value;
        error.WriteError(failure.Message);
        return failure.Kind switch
        {
            FailureKind.Usage => CliApplication.UsageError,
            FailureKind.MissingDependency => CliApplication.MissingDependency,
            _ => CliApplication.Error,
        };
    }
}
