using System.Net;
using System.Net.Http;
using GlassLedge.Plugins.GoogleTasks;

namespace GlassLedge.Plugins.Tests.GoogleTasks;

public sealed class OAuthTests
{
    [Fact]
    public void Pkce_MatchesTheRfc7636TestVector()
    {
        // RFC 7636, appendix B.
        Assert.Equal(
            "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
            Pkce.ChallengeFor("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"));
    }

    [Fact]
    public void Pkce_VerifiersAreFreshAndTheRightLength()
    {
        var a = Pkce.CreateVerifier();
        Assert.Equal(43, a.Length);
        Assert.NotEqual(a, Pkce.CreateVerifier());
        Assert.DoesNotContain('=', a);
    }

    [Fact]
    public void BuildAuthorizationUri_AsksForTasksOnlyWithPkceAndOfflineAccess()
    {
        var uri = GoogleOAuth.BuildAuthorizationUri("id.apps", new Uri("http://127.0.0.1:5000/"), "chal", "st");
        var query = LoopbackReceiver.ParseQuery(uri.Query);

        Assert.StartsWith(GoogleOAuth.AuthorizationEndpoint + "?", uri.AbsoluteUri);
        Assert.Equal("id.apps", query["client_id"]);
        Assert.Equal("http://127.0.0.1:5000/", query["redirect_uri"]);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal(GoogleOAuth.TasksScope, query["scope"]);
        Assert.Equal("chal", query["code_challenge"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal("st", query["state"]);
        Assert.Equal("offline", query["access_type"]);
    }

    [Fact]
    public void CodeFromCallback_ReturnsTheCodeWhenTheStateMatches()
    {
        Assert.Equal("abc", GoogleOAuth.CodeFromCallback(new Dictionary<string, string> { ["code"] = "abc", ["state"] = "s" }, "s"));
    }

    [Fact]
    public void CodeFromCallback_RefusesAMismatchedState()
    {
        Assert.Throws<OAuthException>(() =>
            GoogleOAuth.CodeFromCallback(new Dictionary<string, string> { ["code"] = "abc", ["state"] = "other" }, "s"));
    }

    [Fact]
    public void CodeFromCallback_SaysWhenThePersonCancelled()
    {
        var ex = Assert.Throws<OAuthException>(() =>
            GoogleOAuth.CodeFromCallback(new Dictionary<string, string> { ["error"] = "access_denied" }, "s"));
        Assert.Equal("Sign-in was cancelled.", ex.Message);
    }

    [Fact]
    public void ParseTokenResponse_ReadsTokensAndExpiresAMinuteEarly()
    {
        var now = new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero);

        var token = GoogleOAuth.ParseTokenResponse(
            """{"access_token":"at","expires_in":3599,"refresh_token":"rt","scope":"x","token_type":"Bearer"}""", now);

        Assert.Equal("at", token.AccessToken);
        Assert.Equal("rt", token.RefreshToken);
        Assert.Equal(now.AddSeconds(3539), token.ExpiresAt);
    }

    [Theory]
    [InlineData("""{"error":"invalid_grant"}""", true)]
    [InlineData("""{"error":"invalid_client"}""", true)]
    [InlineData("""{"error":"temporarily_unavailable"}""", false)]
    [InlineData("<html>proxy</html>", false)]
    public void ErrorFromTokenResponse_KnowsWhenToSignInAgain(string body, bool signInNeeded)
    {
        Assert.Equal(signInNeeded, GoogleOAuth.ErrorFromTokenResponse(HttpStatusCode.BadRequest, body).SignInNeeded);
    }

    [Fact]
    public async Task RefreshAsync_PostsTheRefreshGrantToTheTokenEndpoint()
    {
        var handler = new FakeHttpHandler();
        handler.Respond(HttpStatusCode.OK, """{"access_token":"new","expires_in":3600}""");

        var token = await GoogleOAuth.RefreshAsync(new HttpClient(handler), new ClientSecrets("id", "secret"), "rt", default);

        Assert.Equal("new", token.AccessToken);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(GoogleOAuth.TokenEndpoint, request.Uri.AbsoluteUri);
        Assert.Contains("grant_type=refresh_token", request.Body);
        Assert.Contains("refresh_token=rt", request.Body);
    }

    [Fact]
    public void RequestTarget_AndParseQuery_DecodeTheBrowsersRequest()
    {
        var target = LoopbackReceiver.RequestTarget("GET /?state=a%2Bb&code=4%2F0Ab+c&scope=x HTTP/1.1");
        var query = LoopbackReceiver.ParseQuery(target!);

        Assert.Equal("a+b", query["state"]);
        Assert.Equal("4/0Ab c", query["code"]);
        Assert.Null(LoopbackReceiver.RequestTarget("POST / HTTP/1.1"));
    }

    [Fact]
    public async Task LoopbackReceiver_IgnoresOtherRequestsThenReturnsTheSignInResult()
    {
        using var receiver = new LoopbackReceiver();
        var wait = receiver.WaitForCallbackAsync(new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token);
        using var http = new HttpClient();

        var favicon = await http.GetAsync(new Uri(receiver.RedirectUri, "favicon.ico"));
        var callback = await http.GetAsync(new Uri(receiver.RedirectUri, "?code=c1&state=s1"));
        var query = await wait;

        Assert.Equal(HttpStatusCode.NotFound, favicon.StatusCode);
        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
        Assert.Equal("c1", query["code"]);
        Assert.StartsWith("http://127.0.0.1:", receiver.RedirectUri.AbsoluteUri);
    }
}
