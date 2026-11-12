using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>The connection test answers instead of throwing, and says why in the outcome and the log.</summary>
public sealed class GoDaddyConnectionTestTests
{
    /// <summary>A marker that stands for something an exception message might carry and the log must not.</summary>
    private const string MessageMarker = "MESSAGE-MARKER-9001";

    /// <summary>Builds the context of a test of the harness's account.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The context.</returns>
    private static RegistrarTestConnectionContext Test(GoDaddyHarness harness)
    {
        return new RegistrarTestConnectionContext(harness.Connection());
    }

    /// <summary>Builds a plugin over a handler the test scripted.</summary>
    /// <param name="handler">The handler.</param>
    /// <param name="logger">The logger the plugin writes to.</param>
    /// <param name="time">The clock of the plugin, which the deadline of a call runs on.</param>
    /// <returns>The plugin.</returns>
    private static GoDaddyRegistrarPlugin PluginOver(
        ScriptedHandler handler,
        RecordingLogger<GoDaddyRegistrarPlugin> logger,
        FakeTimeProvider time)
    {
        return new GoDaddyRegistrarPlugin(
            new ConfigurationBuilder().Build(),
            logger,
            new FakeTransport(handler),
            GoDaddyHarness.Deadline,
            time);
    }

    /// <summary>A key pair GoDaddy accepts is connected, and the version and the count are not made up.</summary>
    [Fact]
    public async Task TestConnectionAsync_GoodKeyPair_IsConnectedWithNoMadeUpFigures()
    {
        var harness = new GoDaddyHarness();

        var result = await harness.Plugin.TestConnectionAsync(Test(harness), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Null(result.Version);
        Assert.Null(result.AccountCount);
        Assert.Equal("/v1/domains?limit=1", Assert.Single(harness.Server.Requests).PathAndQuery);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A key pair GoDaddy refuses is an authentication failure, logged by status and code.</summary>
    [Fact]
    public async Task TestConnectionAsync_WrongSecret_IsAuthenticationFailed()
    {
        var harness = new GoDaddyHarness();
        var context = new RegistrarTestConnectionContext(harness.Connection() with { ApiKey = "wrong-secret" });

        var result = await harness.Plugin.TestConnectionAsync(context, CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
        var line = Assert.Single(harness.Logger.MessagesAt(LogLevel.Warning));
        Assert.Contains("ListDomains", line, StringComparison.Ordinal);
        Assert.Contains("401", line, StringComparison.Ordinal);
        Assert.DoesNotContain("wrong-secret", line, StringComparison.Ordinal);
    }

    /// <summary>Rate limiting, a server error and a redirect are an unreachable GoDaddy, never an exception.</summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Found)]
    public async Task TestConnectionAsync_NoUsableAnswer_IsUnreachableAndNeverThrows(HttpStatusCode status)
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(status, MessageMarker);

        var result = await harness.Plugin.TestConnectionAsync(Test(harness), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain(MessageMarker, entry.Message, StringComparison.Ordinal));
    }

    /// <summary>A refusal that is neither a rejected key pair nor an outage is unreachable too.</summary>
    [Fact]
    public async Task TestConnectionAsync_OtherRefusal_IsUnreachable()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ =>
            ScriptedHandler.Reply(HttpStatusCode.BadRequest, "{\"code\":\"INVALID_BODY\"}");

        var result = await harness.Plugin.TestConnectionAsync(Test(harness), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A transport failure is unreachable, and only the type of the exception is logged.</summary>
    [Fact]
    public async Task TestConnectionAsync_TransportFailure_IsUnreachableAndOnlyTheTypeIsLogged()
    {
        var logger = new RecordingLogger<GoDaddyRegistrarPlugin>();
        var handler = new ScriptedHandler((_, _) => throw new HttpRequestException(MessageMarker));
        var plugin = PluginOver(handler, logger, new FakeTimeProvider(GoDaddyHarness.Now));

        var result = await plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(new GoDaddyHarness().Connection()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        var line = Assert.Single(logger.MessagesAt(LogLevel.Warning));
        Assert.Contains("GoDaddyUnavailableException", line, StringComparison.Ordinal);
        Assert.DoesNotContain(MessageMarker, line, StringComparison.Ordinal);
    }

    /// <summary>An answer that breaks off while its body is read is unreachable, and the plugin never throws.</summary>
    [Fact]
    public async Task TestConnectionAsync_BodyThatBreaksOff_IsUnreachable()
    {
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new FailingStream(new IOException(MessageMarker))),
        }));
        var logger = new RecordingLogger<GoDaddyRegistrarPlugin>();
        var plugin = PluginOver(handler, logger, new FakeTimeProvider(GoDaddyHarness.Now));

        var result = await plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(new GoDaddyHarness().Connection()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        var line = Assert.Single(logger.MessagesAt(LogLevel.Warning));
        Assert.DoesNotContain(MessageMarker, line, StringComparison.Ordinal);
    }

    /// <summary>A GoDaddy that does not answer before the deadline is unreachable.</summary>
    [Fact]
    public async Task TestConnectionAsync_NoAnswerBeforeTheDeadline_IsUnreachable()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "[]");
        });
        var time = new FakeTimeProvider(GoDaddyHarness.Now);
        var plugin = PluginOver(handler, new RecordingLogger<GoDaddyRegistrarPlugin>(), time);

        var pending = plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(new GoDaddyHarness().Connection()),
            CancellationToken.None);
        time.Advance(GoDaddyHarness.Deadline);
        var result = await pending;

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A caller that cancels gets a cancellation, which is not the answer the test exists to give.</summary>
    [Fact]
    public async Task TestConnectionAsync_CallerCancels_Throws()
    {
        var handler = new ScriptedHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return ScriptedHandler.Reply(HttpStatusCode.OK, "[]");
        });
        var plugin = PluginOver(
            handler,
            new RecordingLogger<GoDaddyRegistrarPlugin>(),
            new FakeTimeProvider(GoDaddyHarness.Now));
        using var source = new CancellationTokenSource();
        var pending = plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(new GoDaddyHarness().Connection()),
            source.Token);

        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    /// <summary>An account without a key pair is not configured, and nothing is sent.</summary>
    [Fact]
    public async Task TestConnectionAsync_AccountWithoutAKeyPair_IsNotConfiguredAndSendsNothing()
    {
        var harness = new GoDaddyHarness();

        var noKey = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(harness.Connection() with { AccountName = null }),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, noKey.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// The test only lists one domain, which records no agreement, so it does not need the consent address: an account
    /// without one is connected all the same.
    /// </summary>
    /// <param name="address">The saved address, or null.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("not an address")]
    public async Task TestConnectionAsync_AccountWithoutAConsentAddress_IsConnected(string? address)
    {
        var harness = new GoDaddyHarness();

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(harness.Connection() with { ClientIp = address }),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Single(harness.Server.Requests);
    }
}
