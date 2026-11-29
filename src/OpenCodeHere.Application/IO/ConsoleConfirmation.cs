using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Application.IO;

/// <summary>Asks on the terminal; refuses when stdin is not interactive.</summary>
public sealed class ConsoleConfirmation : IUserConfirmation
{
    public Result<bool> Confirm(string question)
    {
        if (Console.IsInputRedirected)
        {
            return Failure.Usage(
                $"cannot ask: {question.Trim()} (stdin is not interactive; pass --allow-template-switch to skip)");
        }

        Console.Error.Write(question.EndsWith(' ') ? question : question + " ");
        var answer = Console.ReadLine()?.Trim();
        return Result<bool>.Ok(
            answer is not null
            && (answer.Equals("y", StringComparison.OrdinalIgnoreCase) || answer.Equals("yes", StringComparison.OrdinalIgnoreCase)));
    }
}
