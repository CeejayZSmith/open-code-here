using Och.Application.Abstractions;
using Och.Application.Results;

namespace Och.Application.Services;

/// <summary>
/// <c>och install</c>: seed config/templates (never overwriting) and optionally place the
/// binary / amend PATH. Idempotent.
/// </summary>
public sealed class Install
{
    private readonly IConfigStore _config;

    public Install(IConfigStore config) => _config = config;

    public Result<InstallOutcome> Execute()
    {
        var seed = _config.SeedDefaults(onlyIfMissing: true);
        if (seed.IsFailure)
        {
            return Result<InstallOutcome>.Fail(seed.Error!, seed.FailureKind);
        }

        return Result<InstallOutcome>.Ok(new InstallOutcome(seed.Value));
    }
}

public sealed record InstallOutcome(SeedReport Seed);
