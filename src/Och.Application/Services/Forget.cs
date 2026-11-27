using Och.Application.Abstractions;
using Och.Application.Results;

namespace Och.Application.Services;

/// <summary><c>och forget</c>: delete <c>.och/</c> in a project (and its resume pointer).</summary>
public sealed class Forget
{
    private readonly IStateStore _state;

    public Forget(IStateStore state) => _state = state;

    public Result<Unit> Execute(string projectDir) => _state.Delete(projectDir);
}
