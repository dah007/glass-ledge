using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class PluginSessionsTests
{
    private static readonly PluginCaller Clock = new("clock", Guid.NewGuid());

    [Fact]
    public void Issue_MakesADistinctLongTokenEachTime()
    {
        var sessions = new PluginSessions();

        var first = sessions.Issue(Clock);
        var second = sessions.Issue(Clock);

        Assert.NotEqual(first, second);
        Assert.StartsWith(PluginSessions.TokenPrefix, first);
        Assert.Equal(PluginSessions.TokenPrefix.Length + 64, first.Length);
    }

    [Fact]
    public void Find_ReturnsTheCallerAToken_WasIssuedFor()
    {
        var sessions = new PluginSessions();
        var token = sessions.Issue(Clock);

        Assert.Equal(Clock, sessions.Find(token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("glp_0000")]
    [InlineData("not-a-token")]
    public void Find_RefusesUnknownTokens(string? token)
    {
        var sessions = new PluginSessions();
        sessions.Issue(Clock);

        Assert.Null(sessions.Find(token));
    }

    [Fact]
    public void Revoke_RefusesTheTokenFromThenOn()
    {
        var sessions = new PluginSessions();
        var token = sessions.Issue(Clock);

        sessions.Revoke(token);

        Assert.Null(sessions.Find(token));
        Assert.Equal(0, sessions.Count);
    }

    [Fact]
    public void RevokeWidget_ForgetsOnlyThatWidgetsTokens()
    {
        var sessions = new PluginSessions();
        var other = new PluginCaller("clock", Guid.NewGuid());
        var mine = sessions.Issue(Clock);
        var theirs = sessions.Issue(other);

        sessions.RevokeWidget(Clock.WidgetId);

        Assert.Null(sessions.Find(mine));
        Assert.Equal(other, sessions.Find(theirs));
    }

    [Theory]
    [InlineData("Bearer glp_abc", "glp_abc")]
    [InlineData("bearer  glp_abc ", "glp_abc")]
    [InlineData("Basic Zm9v", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void TokenFromAuthorizationHeader_ReadsOnlyBearerTokens(string? header, string? expected)
    {
        Assert.Equal(expected, PluginSessions.TokenFromAuthorizationHeader(header));
    }
}
