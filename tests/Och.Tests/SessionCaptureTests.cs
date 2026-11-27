using Och.Application.Models;
using Och.Application.Sessions;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class SessionCaptureTests
{
    [Fact]
    public void ParseSessionId_ReadsFirstId()
    {
        var json = """[{"id":"ses_abc123","title":"x"},{"id":"ses_older"}]""";
        Assert.Equal("ses_abc123", SessionCapture.ParseSessionId(json));
    }

    [Fact]
    public void ParseSessionId_EmptyArrayIsNull()
    {
        Assert.Null(SessionCapture.ParseSessionId("[]"));
    }

    [Fact]
    public void ParseSessionId_InvalidJsonIsNull()
    {
        Assert.Null(SessionCapture.ParseSessionId("not json"));
    }

    [Fact]
    public async Task Capture_RunsSessionListAndParses()
    {
        var runtime = new FakeContainerRuntime { CaptureOutput = """[{"id":"ses_new"}]""" };
        var capture = new SessionCapture(runtime);
        var baseSpec = new ContainerRunSpec
        {
            Image = "img",
            Uid = 1,
            Gid = 1,
            Interactive = true,
        };

        var result = await capture.CaptureAsync(baseSpec);

        Assert.True(result.IsSuccess);
        Assert.Equal("ses_new", result.Value);
    }
}
