using OpenCodeHere.Core.Results;
using OpenCodeHere.Core.Templates;
using OpenCodeHere.Application.Process;

namespace OpenCodeHere.Application.Docker;

/// <summary>Builds a template's Dockerfile into <c>och-template-&lt;name&gt;</c>.</summary>
public sealed class DockerImageBuilder : ITemplateImageBuilder
{
    public Task<Result<string?>> EnsureImageAsync(Template templateToBuild, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            if (templateToBuild.Dockerfile is null)
            {
                return Result<string?>.Ok(null);
            }

            var argv = new List<string>
            {
                "docker", "build", "--tag", templateToBuild.ImageTag, "--file", templateToBuild.Dockerfile, templateToBuild.Directory,
            };

            var result = ProcessRunner.Run(argv, inheritTerminal: true);
            return result.ExitCode == 0
                ? Result<string?>.Ok(templateToBuild.ImageTag)
                : Result<string?>.Fail(Failure.Generic($"could not build image for template '{templateToBuild.Name}'"));
        }, cancellationToken);
}
