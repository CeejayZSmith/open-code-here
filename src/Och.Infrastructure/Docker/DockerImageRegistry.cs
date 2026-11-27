using System.Security.Cryptography;
using System.Text;
using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;

namespace Och.Infrastructure.Docker;

/// <summary>
/// Chooses how to acquire a template's image: <c>pinEnv</c> (verbatim), build-on-demand
/// from the template's Dockerfile (tagged by a recipe hash), or pull the base image.
/// </summary>
public sealed class DockerImageRegistry : IImageRegistry
{
    private readonly IProcessRunner _runner;
    private readonly IFileSystem _fs;
    private readonly Func<string, string?> _env;

    public DockerImageRegistry(IProcessRunner runner, IFileSystem fs, Func<string, string?>? environment = null)
    {
        _runner = runner;
        _fs = fs;
        _env = environment ?? Environment.GetEnvironmentVariable;
    }

    public async Task<Result<string>> EnsureImageAsync(Template templateSpec, bool allowPull, CancellationToken ct = default)
    {
        var image = templateSpec.Image;

        // 1. pinEnv: use the pinned image verbatim, skip build/pull.
        if (image.PinEnv is { } pinEnv)
        {
            var pinned = _env(pinEnv);
            if (!string.IsNullOrWhiteSpace(pinned))
            {
                return Result<string>.Ok(pinned);
            }
        }

        // 2. build-on-demand from the template folder's Dockerfile.
        if (image.BuildOnDemand && templateSpec.FolderPath is { } folder)
        {
            var dockerfile = Path.Combine(folder, image.Dockerfile);
            if (_fs.FileExists(dockerfile))
            {
                var tag = BuildTag(templateSpec, folder, dockerfile);
                var existing = await _runner.RunAsync(new ProcessSpec("docker", ["image", "inspect", tag]), ct);
                if (existing.IsSuccess && existing.Value.Succeeded)
                {
                    return Result<string>.Ok(tag);
                }

                var buildArgs = new Dictionary<string, string>();
                if (!string.IsNullOrWhiteSpace(image.Base))
                {
                    buildArgs["BASE_IMAGE"] = image.Base!;
                }

                var spec = new ImageBuildSpec
                {
                    ContextDirectory = folder,
                    Dockerfile = image.Dockerfile,
                    Tag = tag,
                    BuildArgs = buildArgs,
                    Labels = new Dictionary<string, string> { ["och.managed"] = "true" },
                };

                var built = await BuildAsync(spec, ct);
                return built.IsFailure ? Result<string>.Fail(built.Error!, built.FailureKind) : Result<string>.Ok(tag);
            }
        }

        // 3. otherwise pull the base image.
        var baseImage = image.Base
            ?? throw new InvalidOperationException($"template '{templateSpec.Name}' has no image base");

        if (allowPull)
        {
            var exists = await _runner.RunAsync(new ProcessSpec("docker", ["image", "inspect", baseImage]), ct);
            if (!(exists.IsSuccess && exists.Value.Succeeded))
            {
                var pulled = await PullAsync(baseImage, ct);
                if (pulled.IsFailure)
                {
                    return Result<string>.Fail(pulled.Error!, pulled.FailureKind);
                }
            }
        }

        return Result<string>.Ok(baseImage);
    }

    public async Task<Result<Unit>> PullAsync(string image, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync(new ProcessSpec("docker", ["pull", image]), ct);
        if (result.IsFailure)
        {
            return Result<Unit>.Fail(result.Error!, result.FailureKind);
        }

        return result.Value.Succeeded
            ? Result<Unit>.Ok(default)
            : Result<Unit>.Fail($"docker pull {image} failed: {result.Value.StdErr.Trim()}");
    }

    public async Task<Result<Unit>> BuildAsync(ImageBuildSpec spec, CancellationToken ct = default)
    {
        var args = new List<string> { "build", "-t", spec.Tag, "-f", Path.Combine(spec.ContextDirectory, spec.Dockerfile) };
        foreach (var (k, v) in spec.BuildArgs)
        {
            args.Add("--build-arg");
            args.Add($"{k}={v}");
        }

        foreach (var (k, v) in spec.Labels)
        {
            args.Add("--label");
            args.Add($"{k}={v}");
        }

        args.Add(spec.ContextDirectory);

        var result = await _runner.RunAsync(new ProcessSpec("docker", args), ct);
        if (result.IsFailure)
        {
            return Result<Unit>.Fail(result.Error!, result.FailureKind);
        }

        return result.Value.Succeeded
            ? Result<Unit>.Ok(default)
            : Result<Unit>.Fail($"docker build failed: {result.Value.StdErr.Trim()}");
    }

    /// <summary>Tag derived from a hash of the template folder's Dockerfile + base image.</summary>
    public string BuildTag(Template template, string folder, string dockerfile)
    {
        var sb = new StringBuilder();
        sb.Append("base:").Append(template.Image.Base ?? string.Empty).Append('\n');
        sb.Append("dockerfile:").Append(Path.GetFileName(dockerfile)).Append('\n');
        sb.Append(_fs.ReadAllText(dockerfile));

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())))[..12].ToLowerInvariant();
        var name = (template.Name ?? "template").ToLowerInvariant();
        return $"och-{name}:{hash}";
    }
}
