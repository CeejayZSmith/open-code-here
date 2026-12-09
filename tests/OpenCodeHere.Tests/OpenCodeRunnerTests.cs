using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.OpenCode;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Results;
using OpenCodeHere.Core.Templates;

namespace OpenCodeHere.Tests;

public sealed class OpenCodeRunnerTests
{
    private readonly FakeProjectStore _projects = new();
    private readonly FakeConfigStore _config = new();
    private readonly FakeRuntime _runtime = new();
    private readonly FakeTemplates _templates = new();
    private readonly FakeImageBuilder _images = new();
    private readonly FakeConfirmation _confirmation = new();
    private readonly FakeEnvironment _environment = new();
    private readonly FakeFileSystem _files = new();
    private readonly TestCLIWriter _writer = new();

    public OpenCodeRunnerTests()
    {
        _files.Directories.Add("/project");
        _environment.Variables["TERM"] = "screen";
    }

    private OpenCodeRunner Runner() =>
        new(_projects, _config, _runtime, _templates, _images, _confirmation, _environment, _files, _writer);

    private Task<Result<int>> Run(string? template = null, bool allowSwitch = false, bool dryRun = false) =>
        Runner().RunAsync("/project", template, allowSwitch, dryRun, CancellationToken.None);

    [Fact]
    public async Task MissingDirectory_IsUsageFailure()
    {
        var result = await Runner().RunAsync("/missing", null, false, false, CancellationToken.None);

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
    }

    [Fact]
    public async Task UninitializedProject_IsRefusedWithoutRunning()
    {
        _projects.Initialized = false;

        var result = await Run();

        Assert.Equal(FailureKind.NotInitialized, result.Failure!.Value.Kind);
        Assert.Contains("och init /project", result.Failure!.Value.Message);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public void Init_CreatesProject()
    {
        _projects.Initialized = false;

        var result = Runner().Init("/project", null);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _projects.InitCount);
        Assert.Contains("Initialized", _writer.Out.ToString());
    }

    [Fact]
    public void Init_OnInitializedProject_IsUsageFailure()
    {
        var result = Runner().Init("/project", null);

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Equal(0, _projects.InitCount);
        Assert.Contains("already", result.Failure!.Value.Message);
        Assert.Contains("add-additional-directory", result.Failure!.Value.Message);
    }

    [Fact]
    public void Init_WithTemplate_PersistsIt()
    {
        _templates.Add("dotnet");
        _projects.Initialized = false;

        Runner().Init("/project", "dotnet");

        Assert.Equal("dotnet", _projects.SavedTemplate);
    }

    [Fact]
    public void Init_WithShadowedTemplate_WarnsAboutTheOverride()
    {
        _templates.Add("dotnet");
        _templates.Shadowed.Add("dotnet");
        _projects.Initialized = false;

        Runner().Init("/project", "dotnet");

        Assert.Contains("overriding the built-in", _writer.Err.ToString());
    }

    [Fact]
    public async Task Run_WithShadowedTemplate_WarnsAboutTheOverride()
    {
        _templates.Add("dotnet");
        _templates.Shadowed.Add("dotnet");

        await Run(template: "dotnet", dryRun: true);

        Assert.Contains("overriding the built-in", _writer.Err.ToString());
    }

    [Fact]
    public async Task Run_WithoutShadowing_DoesNotWarn()
    {
        _templates.Add("dotnet");

        await Run(template: "dotnet", dryRun: true);

        Assert.DoesNotContain("overriding", _writer.Err.ToString());
    }

    [Fact]
    public void CopyTemplate_CopiesAndReportsDestination()
    {
        var result = Runner().CopyTemplate("dotnet");

        Assert.True(result.IsSuccess);
        Assert.Equal("/user/templates/dotnet", _templates.CopiedTo);
        Assert.Contains("Copied built-in template 'dotnet'", _writer.Out.ToString());
        Assert.Contains("och rebuild", _writer.Out.ToString());
    }

    [Fact]
    public void CopyTemplate_WithoutName_IsUsageFailure()
    {
        var result = Runner().CopyTemplate(null);

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Null(_templates.CopiedTo);
    }

    [Fact]
    public void CopyTemplate_WhenStoreRefuses_SurfacesFailure()
    {
        _templates.CopyFails = true;

        var result = Runner().CopyTemplate("nope");

        Assert.False(result.IsSuccess);
        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
    }

    [Fact]
    public void Init_WithAdditionalDirectory_PersistsIt()
    {
        _files.Directories.Add("/docs-source");
        _projects.Initialized = false;

        var result = Runner().Init("/project", null, ["/docs-source"]);

        Assert.True(result.IsSuccess);
        Assert.Equal(["/docs-source"], _projects.SavedAdditionalDirectories);
        Assert.Contains("/docs-source", _writer.Out.ToString());
        Assert.Contains("/additional/docs-source", _writer.Out.ToString());
    }

    [Fact]
    public void Init_WithMissingAdditionalDirectory_IsUsageFailure()
    {
        _projects.Initialized = false;
        var result = Runner().Init("/project", null, ["/nope"]);

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Contains("/nope", result.Failure!.Value.Message);
        Assert.Null(_projects.SavedAdditionalDirectories);
    }

    [Fact]
    public void AddAdditionalDirectory_ToInitializedProject_PersistsIt()
    {
        _files.Directories.Add("/docs-source");
        _projects.Project = _projects.Project with
        {
            Config = _projects.Project.Config with { AdditionalDirectories = ["/existing"] },
        };

        var result = Runner().AddAdditionalDirectory("/project", "/docs-source");

        Assert.True(result.IsSuccess);
        Assert.Equal(["/existing", "/docs-source"], _projects.SavedAdditionalDirectories);
        Assert.Contains("Added read-only directory /docs-source at /additional/docs-source", _writer.Out.ToString());
    }

    [Fact]
    public void AddAdditionalDirectory_AlreadyPresent_IsNoOp()
    {
        _files.Directories.Add("/docs-source");
        _projects.Project = _projects.Project with
        {
            Config = _projects.Project.Config with { AdditionalDirectories = ["/docs-source"] },
        };

        var result = Runner().AddAdditionalDirectory("/project", "/docs-source");

        Assert.True(result.IsSuccess);
        Assert.Null(_projects.SavedAdditionalDirectories);
        Assert.Contains("already mounted", _writer.Err.ToString());
    }

    [Fact]
    public void AddAdditionalDirectory_MissingDirectory_IsUsageFailure()
    {
        var result = Runner().AddAdditionalDirectory("/project", "/nope");

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Null(_projects.SavedAdditionalDirectories);
    }

    [Fact]
    public void AddAdditionalDirectory_NoDirectory_IsUsageFailure()
    {
        var result = Runner().AddAdditionalDirectory("/project", null);

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
    }

    [Fact]
    public void AddAdditionalDirectory_UninitializedProject_IsNotInitialized()
    {
        _files.Directories.Add("/docs-source");
        _projects.Initialized = false;

        var result = Runner().AddAdditionalDirectory("/project", "/docs-source");

        Assert.Equal(FailureKind.NotInitialized, result.Failure!.Value.Kind);
        Assert.Contains("och init /project", result.Failure!.Value.Message);
    }

    [Fact]
    public async Task Run_MountsAdditionalDirectoriesReadOnly()
    {
        _files.Directories.Add("/docs-source");
        _projects.Project = _projects.Project with
        {
            Config = _projects.Project.Config with { AdditionalDirectories = ["/docs-source"] },
        };

        await Run();

        var mount = Assert.Single(_runtime.Ran!.ReadOnlyMounts);
        Assert.Equal("/docs-source", mount.HostPath);
        Assert.Equal("/additional/docs-source", mount.ContainerPath);
    }

    [Fact]
    public void Init_WithUnknownTemplate_IsUsageFailure()
    {
        _projects.Initialized = false;
        var result = Runner().Init("/project", "nope");

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Contains("nope", result.Failure!.Value.Message);
    }

    [Fact]
    public async Task DryRun_PrintsQuotedCommandAndDoesNotRun()
    {
        var result = await Run(dryRun: true);

        Assert.True(result.IsSuccess);
        Assert.Null(_runtime.Ran);
        Assert.Contains("'arg with space'", _writer.Out.ToString());
        Assert.Contains("# no template", _writer.Out.ToString());
    }

    [Fact]
    public async Task DryRun_NamesTheTemplateInUse()
    {
        _templates.Add("dotnet");

        await Run(template: "dotnet", dryRun: true);

        Assert.Contains("# template: dotnet", _writer.Out.ToString());
    }

    [Fact]
    public async Task Run_BuildsRunFromProjectAndHost()
    {
        var result = await Run();

        Assert.True(result.IsSuccess);
        var run = _runtime.Ran!;
        Assert.Equal(OpenCodeRun.DefaultImage, run.Image);
        Assert.Equal(ProjectId.ContainerName("abc"), run.ContainerName);
        Assert.Equal(ProjectId.VolumeName("abc"), run.VolumeName);
        Assert.Equal(1000, run.Uid);
        Assert.Equal("screen", run.Environment["TERM"]);
    }

    [Fact]
    public async Task NoTemplate_UsesUserConfigAndStockImage()
    {
        _config.Result = new SecretInputs("/cfg/opencode.json", "/cfg/keys", null);

        await Run();

        Assert.Equal("/cfg/opencode.json", _runtime.Ran!.Secrets.OpencodeConfigPath);
        Assert.Equal("/cfg/keys", _runtime.Ran!.Secrets.KeysDirectory);
        Assert.Empty(_images.Calls);
    }

    [Fact]
    public async Task ConfiguredTemplate_IsUsedWithoutAsking()
    {
        _templates.Add("dotnet", opencodeConfig: "/templates/dotnet/opencode.json");
        _projects.Project = _projects.Project with { Config = _projects.Project.Config with { Template = "dotnet" } };
        _config.Result = new SecretInputs("/cfg/opencode.json", null, null);

        await Run();

        Assert.Null(_confirmation.Asked);
        Assert.Equal("/templates/dotnet/opencode.json", _config.TemplateConfig);
    }

    [Fact]
    public async Task TemplateConfig_NeverReplacesTheUserConfig()
    {
        // The user's own opencode.json owns providers/model/keys; a template contributes through
        // the merged system config instead (regression: it used to replace the user's mount).
        _templates.Add("unity", opencodeConfig: "/templates/unity/opencode.json", keys: "/templates/unity/keys");
        _config.Result = new SecretInputs("/cfg/opencode.json", "/cfg/keys", "/cfg/secrets.env");

        await Run(template: "unity");

        var secrets = _runtime.Ran!.Secrets;
        Assert.Equal("/cfg/opencode.json", secrets.OpencodeConfigPath);
        Assert.Equal("/templates/unity/opencode.json", _config.TemplateConfig);
        Assert.Equal("/templates/unity/keys", secrets.KeysDirectory);
        Assert.Equal("/cfg/secrets.env", secrets.SecretsEnvPath);
    }

    [Fact]
    public async Task NoTemplate_BaselineAsksForShell()
    {
        await Run();

        Assert.False(_config.LastAllowShell);
    }

    [Fact]
    public async Task TemplateWithAllowShell_LetsShellRunWithoutPrompting()
    {
        _templates.Add("dotnet", allowShell: true);
        _config.Result = new SecretInputs(null, null, null);

        await Run(template: "dotnet");

        Assert.True(_config.LastAllowShell);
    }

    [Fact]
    public async Task TemplateEnvFile_ReplacesUserSecretsEnv()
    {
        _templates.Add("unity", env: "/cfg/templates/unity/.env");
        _config.Result = new SecretInputs(null, null, "/cfg/secrets.env");

        await Run(template: "unity");

        Assert.Equal("/cfg/templates/unity/.env", _runtime.Ran!.Secrets.SecretsEnvPath);
    }

    [Fact]
    public async Task TemplateAgentsFile_IsMountedForTheRun()
    {
        _templates.Templates["unity"] = new OpenCodeHere.Core.Templates.Template(
            "unity", "/templates/unity", null, null, null, null, "/templates/unity/AGENTS.md");

        await Run(template: "unity");

        Assert.Equal("/templates/unity/AGENTS.md", _runtime.Ran!.AgentsFile);
    }

    [Fact]
    public async Task NoTemplate_HasNoAgentsFile()
    {
        await Run();

        Assert.Null(_runtime.Ran!.AgentsFile);
    }

    [Fact]
    public async Task TemplateWithDockerfile_UsesBuiltImage()
    {
        _templates.Add("dotnet", dockerfile: "/templates/dotnet/Dockerfile");

        await Run(template: "dotnet");

        Assert.Equal("och-template-dotnet", _runtime.Ran!.Image);
        Assert.Equal("dotnet", Assert.Single(_images.Calls));
    }

    [Fact]
    public async Task UnknownTemplate_IsUsageFailureAndDoesNotRun()
    {
        var result = await Run(template: "nope");

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public async Task SwitchingTemplate_AsksAndPersistsWhenAccepted()
    {
        _templates.Add("dotnet");
        _templates.Add("unity");
        _projects.Project = _projects.Project with { Config = _projects.Project.Config with { Template = "dotnet" } };

        await Run(template: "unity");

        Assert.NotNull(_confirmation.Asked);
        Assert.Equal("unity", _projects.SavedTemplate);
        Assert.NotNull(_runtime.Ran);
    }

    [Fact]
    public async Task SwitchingTemplate_AbortsWhenDeclined()
    {
        _templates.Add("dotnet");
        _templates.Add("unity");
        _projects.Project = _projects.Project with { Config = _projects.Project.Config with { Template = "dotnet" } };
        _confirmation.Answer = false;

        var result = await Run(template: "unity");

        Assert.False(result.IsSuccess);
        Assert.Null(_projects.SavedTemplate);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public async Task SwitchingTemplate_WithAllowSwitch_SkipsPrompt()
    {
        _templates.Add("dotnet");
        _templates.Add("unity");
        _projects.Project = _projects.Project with { Config = _projects.Project.Config with { Template = "dotnet" } };

        await Run(template: "unity", allowSwitch: true);

        Assert.Null(_confirmation.Asked);
        Assert.NotNull(_runtime.Ran);
    }

    [Fact]
    public async Task NonInteractiveSwitch_IsUsageFailure()
    {
        _templates.Add("dotnet");
        _templates.Add("unity");
        _projects.Project = _projects.Project with { Config = _projects.Project.Config with { Template = "dotnet" } };
        _confirmation.Answer = null;

        var result = await Run(template: "unity");

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public async Task Rebuild_ForcesNoCacheAndFreshContainer()
    {
        _templates.Add("dotnet", dockerfile: "/templates/dotnet/Dockerfile");

        await Runner().RebuildAsync("/project", "dotnet", false, false, CancellationToken.None);

        Assert.Equal("dotnet", Assert.Single(_images.Calls));
        Assert.Equal(1, _runtime.RemoveCount);
        Assert.NotNull(_runtime.Ran);
    }

    [Fact]
    public async Task Destroy_RemovesContainerOnlyByDefault()
    {
        var result = await Runner().DestroyAsync("/project", removeVolumes: false, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _runtime.RemoveCount);
        Assert.Equal(0, _runtime.RemoveVolumeCount);
        Assert.Contains("Removed container", _writer.Out.ToString());
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public async Task Destroy_WithVolumes_RemovesVolumeToo()
    {
        var result = await Runner().DestroyAsync("/project", removeVolumes: true, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _runtime.RemoveVolumeCount);
        Assert.Contains("Removed volume", _writer.Out.ToString());
    }

    [Fact]
    public async Task Destroy_UninitializedProject_IsRefused()
    {
        _projects.Initialized = false;

        var result = await Runner().DestroyAsync("/project", removeVolumes: true, CancellationToken.None);

        Assert.Equal(FailureKind.NotInitialized, result.Failure!.Value.Kind);
        Assert.Equal(0, _runtime.RemoveCount);
        Assert.Equal(0, _runtime.RemoveVolumeCount);
    }

    [Fact]
    public async Task NonZeroExit_IsFailure()
    {
        _runtime.ExitCode = 1;

        var result = await Run();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
    }

    [Fact]
    public async Task DockerFailure_SurfacesAsFailureAndDoesNotRun()
    {
        _runtime.OwnershipResult = Failure.MissingDependency("no docker");

        var result = await Run();

        Assert.Equal(FailureKind.MissingDependency, result.Failure!.Value.Kind);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public void Init_WithTemplateButProjectTemplate_IsUsageFailure()
    {
        _templates.AddProject();
        _projects.Initialized = false;

        var result = Runner().Init("/project", "dotnet");

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Contains("och-template/", result.Failure!.Value.Message);
        Assert.Equal(0, _projects.InitCount);
    }

    [Fact]
    public void Init_ProjectTemplateOnly_MentionsIt()
    {
        _templates.AddProject();
        _projects.Initialized = false;

        var result = Runner().Init("/project", null);

        Assert.True(result.IsSuccess);
        Assert.Contains("project template och-template/", _writer.Out.ToString());
    }

    [Fact]
    public async Task Run_WithExplicitTemplateButProjectTemplate_IsUsageFailure()
    {
        _templates.Add("dotnet");
        _templates.AddProject();

        var result = await Run(template: "dotnet");

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Contains("och-template/", result.Failure!.Value.Message);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public async Task Run_ProjectTemplateOnly_RunsWithIt()
    {
        _templates.AddProject(dockerfile: "/project/och-template/Dockerfile", agents: "/project/och-template/AGENTS.md");

        var result = await Run();

        Assert.True(result.IsSuccess);
        Assert.NotNull(_runtime.Ran);
        Assert.Equal("och-template-project-defined", _runtime.Ran!.Image);
        Assert.Equal("/project/och-template/AGENTS.md", _runtime.Ran.AgentsFile);
        Assert.Equal(Template.ProjectName, Assert.Single(_images.Calls));
        Assert.Null(_confirmation.Asked);
    }

    [Fact]
    public async Task Run_ProjectTemplateSupersedesConfiguredTemplate_AsksAndStopsWhenDeclined()
    {
        _templates.Add("dotnet");
        _templates.AddProject(dockerfile: "/project/och-template/Dockerfile");
        _projects.Project = _projects.Project with { Config = _projects.Project.Config with { Template = "dotnet" } };
        _confirmation.Answer = false;

        var result = await Run();

        Assert.False(result.IsSuccess);
        Assert.NotNull(_confirmation.Asked);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public async Task Run_ProjectTemplateSupersedesConfiguredTemplate_RunsWhenAccepted()
    {
        _templates.Add("dotnet");
        _templates.AddProject(dockerfile: "/project/och-template/Dockerfile");
        _projects.Project = _projects.Project with { Config = _projects.Project.Config with { Template = "dotnet" } };
        _confirmation.Answer = true;

        var result = await Run();

        Assert.True(result.IsSuccess);
        Assert.Equal("och-template-project-defined", _runtime.Ran!.Image);
        Assert.Null(_projects.SavedTemplate);
    }

    [Fact]
    public async Task Run_ProjectTemplateWithConfiguredAndNonInteractive_IsUsageFailure()
    {
        _templates.Add("dotnet");
        _templates.AddProject();
        _projects.Project = _projects.Project with { Config = _projects.Project.Config with { Template = "dotnet" } };
        _confirmation.Answer = null;

        var result = await Run();

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public async Task Run_ProjectTemplateLookupFailure_Surfaces()
    {
        _templates.ProjectLookupFails = true;

        var result = await Run();

        Assert.False(result.IsSuccess);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public async Task Run_ProjectTemplate_UsesUserKeysAndEnv()
    {
        _templates.AddProject(opencodeConfig: "/project/och-template/opencode.json");
        _config.Result = new SecretInputs("/cfg/opencode.json", "/cfg/keys", "/cfg/secrets.env");

        await Run();

        var secrets = _runtime.Ran!.Secrets;
        Assert.Equal("/cfg/opencode.json", secrets.OpencodeConfigPath);
        Assert.Equal("/project/och-template/opencode.json", _config.TemplateConfig);
        Assert.Equal("/cfg/keys", secrets.KeysDirectory);
        Assert.Equal("/cfg/secrets.env", secrets.SecretsEnvPath);
    }

    [Fact]
    public void Info_ProjectTemplate_ShowsProjectDefined()
    {
        _templates.Add("dotnet");
        _templates.AddProject(dockerfile: "/project/och-template/Dockerfile");
        _projects.Project = _projects.Project with { Config = _projects.Project.Config with { Template = "dotnet" } };

        var result = Runner().Info("/project");

        Assert.True(result.IsSuccess);
        Assert.Contains("project-defined (och-template/)", _writer.Out.ToString());
        Assert.Contains("och-template-project-defined", _writer.Out.ToString());
    }

    [Fact]
    public void CopyTemplate_ToProject_CopiesIntoOchTemplate()
    {
        var result = Runner().CopyTemplate("dotnet", toProject: true, directory: "/project");

        Assert.True(result.IsSuccess);
        Assert.Equal("/project/och-template", _templates.CopiedToProject);
        Assert.Null(_templates.CopiedTo);
        Assert.Contains("Commit och-template/", _writer.Out.ToString());
    }
}
