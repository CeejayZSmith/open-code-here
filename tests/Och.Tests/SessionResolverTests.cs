using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;

namespace Och.Tests;

public sealed class SessionResolverTests
{
    private static RunOptions Options() => new()
    {
        ProjectDir = "/proj",
        TemplateName = "full",
        Uid = 1000,
        Gid = 1000,
    };

    private static ProjectState State(string? last) => new()
    {
        Template = "full",
        ProjectDir = "/proj",
        ContainerName = "och-x",
        LastSession = last,
    };

    [Fact]
    public void ExplicitSession_Wins()
    {
        var r = SessionResolver.Resolve(State("ses_old"), Options() with { SessionId = "ses_new" });
        Assert.False(r.IsNew);
        Assert.Equal("ses_new", r.SessionId);
    }

    [Fact]
    public void NewFlag_OverridesStoredSession()
    {
        var r = SessionResolver.Resolve(State("ses_old"), Options() with { NewSession = true });
        Assert.True(r.IsNew);
        Assert.Null(r.SessionId);
    }

    [Fact]
    public void StoredSession_IsResumedByDefault()
    {
        var r = SessionResolver.Resolve(State("ses_old"), Options());
        Assert.False(r.IsNew);
        Assert.Equal("ses_old", r.SessionId);
    }

    [Fact]
    public void NoStoredSession_StartsNew()
    {
        var r = SessionResolver.Resolve(State(null), Options());
        Assert.True(r.IsNew);
    }

    [Fact]
    public void NoState_StartsNew()
    {
        var r = SessionResolver.Resolve(null, Options());
        Assert.True(r.IsNew);
    }
}

public sealed class ProjectIdentityTests
{
    [Fact]
    public void Hash_IsDeterministicAndStable()
    {
        var a = ProjectIdentity.Hash("/proj");
        var b = ProjectIdentity.Hash("/proj/");
        Assert.Equal(a, b);
        Assert.Equal(12, a.Length);
    }

    [Fact]
    public void Hash_IgnoresTrailingSlash()
    {
        Assert.Equal(ProjectIdentity.Hash("/proj"), ProjectIdentity.Hash("/proj/"));
    }
}
