using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>och doctor proves (read-only) that a run keeps the project contained in Docker.</summary>
public sealed class DoctorTests
{
    private static RunOptions Options(string project = "/proj") => new()
    {
        ProjectDir = project,
        TemplateName = "full",
        Uid = 1000,
        Gid = 1000,
    };

    private static (Doctor doctor, FakeFileSystem fs) Create()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var sut = new Doctor(new RunProject(fs, new StubConfigStore(fs)), new FakeContainerRuntime(), fs);
        return (sut, fs);
    }

    private static Template FullTemplate() => new()
    {
        Name = "full",
        Image = new TemplateImage { Base = "img:1" },
        Mounts = [new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main" }],
        Volumes = [new TemplateVolume { Name = "opencode-data", Target = "/home/opencode/.local/share/opencode" }],
    };

    [Fact]
    public async Task Doctor_ReportsSecretsInSharedPaths()
    {
        var (doctor, fs) = Create();
        fs.AddFile("/proj/.env", "TOKEN=1");

        var report = (await doctor.ExecuteAsync(FullTemplate(), Options())).Value;

        var secrets = Assert.Single(report.Checks, c => c.Name == "secrets");
        Assert.True(secrets.Ok);
        Assert.Contains(".env", secrets.Detail);
    }

    [Fact]
    public async Task UnityLayout_PassesAllChecks()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var doctor = new Doctor(new RunProject(fs, new StubConfigStore(fs)), new FakeContainerRuntime(), fs);
        var template = FullTemplate() with
        {
            Project = new ProjectLayout
            {
                Shared = [new ProjectSharedPath { Path = "Assets" }],
                Private = ["Library", "Temp"],
            },
        };

        var report = (await doctor.ExecuteAsync(template, Options())).Value;

        Assert.True(report.Ok, string.Join("; ", report.Checks.Where(c => !c.Ok).Select(c => $"{c.Name}: {c.Detail}")));
    }

    [Fact]
    public async Task HealthyProject_PassesAllChecks()
    {
        var (doctor, _) = Create();

        var report = (await doctor.ExecuteAsync(FullTemplate(), Options())).Value;

        Assert.True(report.Ok);
        Assert.All(report.Checks, c => Assert.True(c.Ok, $"{c.Name}: {c.Detail}"));
        Assert.Contains(report.Checks, c => c.Name == "persistence" && c.Detail.Contains("1 project-scoped"));
    }

    [Fact]
    public async Task HostPathOutsideProject_IsReportedAsFailure()
    {
        var (doctor, _) = Create();
        var leaky = FullTemplate() with
        {
            Mounts =
            [
                new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main" },
                new TemplateMount { Source = "~/secrets", Target = "/workspace/main/secrets" },
            ],
        };

        var report = (await doctor.ExecuteAsync(leaky, Options())).Value;

        Assert.False(report.Ok);
        var host = Assert.Single(report.Checks, c => c.Name == "host paths");
        Assert.False(host.Ok);
        Assert.Contains("/home/test/secrets", host.Detail);
    }

    [Fact]
    public async Task ProjectPathWithoutVolumeOrBind_IsAContainmentFailure()
    {
        var (doctor, _) = Create();
        // A mount with neither source nor volume would end up in the container rootfs.
        var leaky = FullTemplate() with
        {
            Volumes = [],
            Mounts = [new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main" }],
        };

        var report = (await doctor.ExecuteAsync(leaky, Options())).Value;

        Assert.False(report.Ok);
        Assert.Contains(report.Checks, c => c.Name == "persistence" && !c.Ok);
    }

    [Fact]
    public async Task ReportsDockerUnavailable_AsFailure()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var offline = new OfflineRuntime();
        var doctor = new Doctor(new RunProject(fs, new StubConfigStore(fs)), offline, fs);

        var report = (await doctor.ExecuteAsync(FullTemplate(), Options())).Value;

        Assert.False(report.Ok);
        Assert.False(Assert.Single(report.Checks, c => c.Name == "docker").Ok);
    }

    private sealed class OfflineRuntime : IContainerRuntime
    {
        public Task<Result<int>> RunAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
            Task.FromResult(Result<int>.Ok(0));

        public Task<Result<int>> RunOneShotAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
            Task.FromResult(Result<int>.Ok(0));

        public Task<Result<string>> CaptureAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
            Task.FromResult(Result<string>.Ok(string.Empty));

        public Task<Result<Unit>> EnsureVolumeAsync(string name, IReadOnlyDictionary<string, string> labels, CancellationToken ct = default) =>
            Task.FromResult(Result<Unit>.Ok(default));

        public Task<Result<bool>> VolumeExistsAsync(string name, CancellationToken ct = default) =>
            Task.FromResult(Result<bool>.Ok(false));

        public Task<Result<Unit>> CopyVolumeAsync(string source, string destination, CancellationToken ct = default) =>
            Task.FromResult(Result<Unit>.Ok(default));

        public Task<Result<IReadOnlyList<string>>> RemoveManagedAsync(
            IReadOnlyDictionary<string, string> labels,
            ManagedResource kinds,
            CancellationToken ct = default) =>
            Task.FromResult(Result<IReadOnlyList<string>>.Ok([]));

        public Task<Result<bool>> IsAvailableAsync(CancellationToken ct = default) =>
            Task.FromResult(Result<bool>.Ok(false));
    }
}
