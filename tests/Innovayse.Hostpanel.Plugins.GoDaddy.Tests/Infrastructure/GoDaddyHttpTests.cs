using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Infrastructure;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Infrastructure;

/// <summary>
/// What the plugin sends and how it reads the answer: the header, the address, the limits and the deadline.
/// </summary>
public sealed class GoDaddyHttpTests
{
    /// <summary>A marker that stands for something that must never be repeated in an exception.</summary>
    private const string BodyMarker = "BODY-MARKER-4711";

    /// <summary>Builds the client over a handler.</summary>
    /// <param name="handler">The handler.</param>
    /// <param name="time">The clock the deadline runs on, or null for one the test never moves.</param>
    /// <returns>The client.</returns>
    private static GoDaddyHttp Http(ScriptedHandler handler, FakeTimeProvider? time = null)
    {
        return new GoDaddyHttp(
            new FakeTransport(handler),
            GoDaddyHarness.Deadline,
            time ?? new FakeTimeProvider(GoDaddyHarness.Now));
    }

    /// <summary>Builds a read call.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The call.</returns>
    private static GoDaddyCall Get(string path = "/v1/domains/example.com")
    {
        return new GoDaddyCall(GoDaddyOperations.GetDomain, HttpMethod.Get, path);
    }

    /// <summary>The key and the secret go in the authorization header and nowhere else.</summary>
    [Fact]
    public async Task SendAsync_Request_CarriesTheKeyPairOnlyInTheAuthorizationHeader()
    {
        var handler = ScriptedHandler.Always(HttpStatusCode.OK, "{}");
        var call = new GoDaddyCall(GoDaddyOperations.ChangeDomain, HttpMethod.Patch, "/v1/domains/example.com", "{}");

        await Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), call, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("sso-key " + GoDaddyHarness.Key + ":" + GoDaddyHarness.Secret, request.Authorization);
        Assert.DoesNotContain(GoDaddyHarness.Key, request.PathAndQuery, StringComparison.Ordinal);
        Assert.DoesNotContain(GoDaddyHarness.Secret, request.PathAndQuery, StringComparison.Ordinal);
        Assert.DoesNotContain(GoDaddyHarness.Secret, request.Body, StringComparison.Ordinal);
        Assert.Equal("{}", request.Body);
    }

    /// <summary>
    /// The address is the host of the environment the connection names, joined with the path of the call.
    /// </summary>
    [Fact]
    public async Task SendAsync_Request_GoesToTheHostOfTheEnvironment()
    {
        var live = ScriptedHandler.Always(HttpStatusCode.OK, "{}");
        var test = ScriptedHandler.Always(HttpStatusCode.OK, "{}");

        var call = Get("/v1/domains?limit=1");

        await Http(live).SendAsync(GoDaddyHarness.CheckedConnection(), call, CancellationToken.None);
        await Http(test).SendAsync(GoDaddyHarness.CheckedConnection(true), call, CancellationToken.None);

        Assert.Equal("api.godaddy.com", Assert.Single(live.Requests).Host);
        Assert.Equal("api.ote-godaddy.com", Assert.Single(test.Requests).Host);
        Assert.Equal("/v1/domains?limit=1", Assert.Single(test.Requests).PathAndQuery);
    }

    /// <summary>A refusal of the API is returned with its status and its body, not thrown.</summary>
    [Fact]
    public async Task SendAsync_ClientError_IsReturnedNotThrown()
    {
        var handler = ScriptedHandler.Always(HttpStatusCode.UnprocessableEntity, "{\"code\":\"X\"}");

        var reply = await Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, reply.Status);
        Assert.False(reply.IsSuccess);
        Assert.Equal("{\"code\":\"X\"}", reply.Body);
    }

    /// <summary>Rate limiting leaves the result unknown, so it throws and the body is not in the message.</summary>
    [Fact]
    public async Task SendAsync_TooManyRequests_ThrowsWithoutTheBody()
    {
        var handler = ScriptedHandler.Always(HttpStatusCode.TooManyRequests, BodyMarker);

        var thrown = await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(GoDaddyUnavailableKind.RateLimited, thrown.Kind);
        Assert.Contains("HTTP 429", thrown.Message, StringComparison.Ordinal);
        Assert.Contains(GoDaddyOperations.GetDomain, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every server error leaves the result unknown, so it throws and the body is not in the message.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task SendAsync_ServerError_ThrowsWithoutTheBody(HttpStatusCode status)
    {
        var handler = ScriptedHandler.Always(status, BodyMarker);

        var thrown = await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(GoDaddyUnavailableKind.ServerError, thrown.Kind);
        Assert.Contains($"HTTP {(int)status}", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A call that does not finish before the deadline throws as unavailable, with no status.</summary>
    [Fact]
    public async Task SendAsync_NoAnswerBeforeTheDeadline_ThrowsUnavailableWithoutAStatus()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
        });

        var time = new FakeTimeProvider(GoDaddyHarness.Now);
        var pending = Http(handler, time).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None);
        time.Advance(GoDaddyHarness.Deadline);

        var thrown = await Assert.ThrowsAsync<GoDaddyUnavailableException>(() => pending);

        Assert.Equal(GoDaddyUnavailableKind.Timeout, thrown.Kind);
        Assert.DoesNotContain("HTTP", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>The deadline also covers the body: a body that never ends is cut off when the time is up.</summary>
    [Fact]
    public async Task SendAsync_BodyThatStalls_ThrowsUnavailableAtTheDeadline()
    {
        var stalling = new StallingStream();
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(stalling),
        }));

        var time = new FakeTimeProvider(GoDaddyHarness.Now);
        var pending = Http(handler, time).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None);
        await stalling.ReadEntered;
        time.Advance(GoDaddyHarness.Deadline);

        var thrown = await Assert.ThrowsAsync<GoDaddyUnavailableException>(() => pending);

        Assert.Equal(GoDaddyUnavailableKind.Timeout, thrown.Kind);
        Assert.DoesNotContain("HTTP", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A call that is not past its deadline yet is still waiting for the answer.</summary>
    [Fact]
    public async Task SendAsync_ClockShortOfTheDeadline_KeepsWaiting()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
        });
        using var source = new CancellationTokenSource();
        var time = new FakeTimeProvider(GoDaddyHarness.Now);
        var pending = Http(handler, time).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), source.Token);

        time.Advance(GoDaddyHarness.Deadline - TimeSpan.FromSeconds(1));

        Assert.False(pending.IsCompleted);
        await source.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    /// <summary>A caller that cancels gets a cancellation, not an unavailable GoDaddy.</summary>
    [Fact]
    public async Task SendAsync_CallerCancels_ThrowsOperationCanceled()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
        });
        using var source = new CancellationTokenSource();
        var pending = Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), source.Token);

        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    /// <summary>A body that never ends is not read to the end: the read stops at the limit.</summary>
    [Fact]
    public async Task SendAsync_EndlessBody_StopsAtTheLimit()
    {
        var endless = new EndlessStream();
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(endless),
        }));

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));

        var limit = GoDaddyLimits.MaxResponseBytes + 16384;
        Assert.True(endless.BytesServed <= limit, "The reader went on past the limit.");
    }

    /// <summary>
    /// An answer that announces a length over the limit is refused before a byte of the body is read.
    /// </summary>
    [Fact]
    public async Task SendAsync_AnnouncedLengthOverTheLimit_ThrowsWithoutReadingTheBody()
    {
        var endless = new EndlessStream();
        var handler = new ScriptedHandler((_, _) =>
        {
            var content = new StreamContent(endless);
            content.Headers.ContentLength = GoDaddyLimits.MaxResponseBytes + 1L;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(0, endless.BytesServed);
    }

    /// <summary>
    /// An answer that comes from another host, as after a redirect the transport followed, is not GoDaddy's, whatever
    /// it says.
    /// </summary>
    [Fact]
    public async Task SendAsync_AnswerFromAnotherHost_ThrowsWithoutReadingIt()
    {
        var handler = new ScriptedHandler((_, _) =>
        {
            var response = ScriptedHandler.Reply(HttpStatusCode.OK, BodyMarker);
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://other.example.test/v1/domains");
            return Task.FromResult(response);
        });

        var thrown = await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("other.example.test", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A failure of the transport throws as an unavailable GoDaddy without its cause, whose text and inner exceptions
    /// can carry the address that was called.
    /// </summary>
    [Fact]
    public async Task SendAsync_TransportFailure_ThrowsUnavailableWithoutTheCause()
    {
        var handler = new ScriptedHandler((_, _) => Task.FromException<HttpResponseMessage>(
            new HttpRequestException("connect to hidden-host.example.test failed", new IOException("socket detail"))));

        var thrown = await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(GoDaddyUnavailableKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("hidden-host", thrown.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("socket detail", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A connection that breaks off while the body is read throws as an unavailable GoDaddy without its cause, as a
    /// failure before the answer does, whether the stream reports it as an I/O failure or as the HTTP kind of one.
    /// </summary>
    /// <param name="useHttpFailure">Whether the stream throws the HTTP kind of I/O failure.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendAsync_BodyThatBreaksOff_ThrowsUnavailableWithoutTheCause(bool useHttpFailure)
    {
        var inner = new IOException("socket detail");
        Exception failure = useHttpFailure
            ? new HttpIOException(HttpRequestError.ResponseEnded, "connection to hidden-host.example.test lost", inner)
            : new IOException("connection to hidden-host.example.test lost", inner);
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new FailingStream(failure)),
        }));

        var thrown = await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.Equal(GoDaddyUnavailableKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("hidden-host", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden-host", thrown.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("socket detail", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer from the host of the environment over another scheme or on another port is not GoDaddy's either.
    /// </summary>
    /// <param name="scheme">The scheme of the address the answer came from.</param>
    /// <param name="port">The port of the address the answer came from.</param>
    [Theory]
    [InlineData("http", 443)]
    [InlineData("https", 8443)]
    public async Task SendAsync_AnswerFromAnotherSchemeOrPort_ThrowsWithoutReadingIt(string scheme, int port)
    {
        var handler = new ScriptedHandler((_, _) =>
        {
            var response = ScriptedHandler.Reply(HttpStatusCode.OK, BodyMarker);
            var origin = new UriBuilder(GoDaddyHarness.CheckedConnection().BaseUri) { Scheme = scheme, Port = port };
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, origin.Uri);
            return Task.FromResult(response);
        });

        var thrown = await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));

        Assert.DoesNotContain(BodyMarker, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every call carries a tracking id of its own, and an exception names it, so a lost answer can be matched on
    /// GoDaddy's side. It is a tracking id, not an idempotency key: the Domains API has none.
    /// </summary>
    [Fact]
    public async Task SendAsync_Request_CarriesATrackingIdThatAnExceptionNames()
    {
        var handler = ScriptedHandler.Always(HttpStatusCode.ServiceUnavailable, BodyMarker);

        var thrown = await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));
        await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None));

        var first = handler.Requests[0].RequestId;
        Assert.Equal(32, first.Length);
        Assert.NotEqual(first, handler.Requests[1].RequestId);
        Assert.Contains(first, thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A body well inside the limit is read whole.</summary>
    [Fact]
    public async Task SendAsync_LargeBodyInsideTheLimit_IsReadWhole()
    {
        var body = new string('a', 1024 * 1024);
        var handler = ScriptedHandler.Always(HttpStatusCode.OK, body);

        var reply = await Http(handler).SendAsync(GoDaddyHarness.CheckedConnection(), Get(), CancellationToken.None);

        Assert.Equal(body.Length, reply.Body.Length);
    }

    /// <summary>
    /// The transport the plugin sends through does not follow a redirect, which is the rule of the SDK's contract, so
    /// a credential is never sent on to the address an answer names.
    /// </summary>
    [Fact]
    public async Task Transport_RedirectAnswer_IsNotFollowed()
    {
        using var handler = new SocketsHttpHandler { AllowAutoRedirect = false };

        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(new FakeTransport(handler).CreateClient);
    }
}
