using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class TerminalEnvTests
{
    private static RunProject Create()
    {
        var fs = new FakeFileSystem();
        return new RunProject(fs, new StubConfigStore(fs));
    }

    [Fact]
    public void Assemble_ForwardsEnvironmentIntoRunSpec()
    {
        var sut = Create();
        var opts = new RunOptions
        {
            ProjectDir = "/proj",
            TemplateName = "unity",
            Uid = 1000,
            Gid = 1000,
            Environment = new Dictionary<string, string> { ["TERM"] = "xterm-256color" },
        };
        var template = new Template
        {
            Name = "unity",
            Image = new TemplateImage { Base = "img" },
            Mounts = [new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main" }],
        };

        var result = sut.Assemble(template, null, opts, "img:1");

        Assert.Equal("xterm-256color", result.Value.Environment!["TERM"]);
    }
}
