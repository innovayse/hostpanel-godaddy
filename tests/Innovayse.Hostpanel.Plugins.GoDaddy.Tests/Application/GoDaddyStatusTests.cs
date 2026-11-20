using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.GoDaddy.Application;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>
/// The status the Integrations page shows: the connection test run with the saved settings, reported in the SDK's
/// terms with a sentence of its own for each cause.
/// </summary>
public sealed class GoDaddyStatusTests
{
    /// <summary>The prefix of every saved setting key of this plugin.</summary>
    private const string KeyPrefix = "integration:godaddy:";

    /// <summary>Builds a plugin that reads the given saved settings and talks to a fresh fake GoDaddy.</summary>
    /// <param name="server">The fake GoDaddy, set for the test to arrange and inspect.</param>
    /// <param name="settings">The saved settings by key, without the prefix.</param>
    /// <returns>The plugin.</returns>
    private static GoDaddyRegistrarPlugin Plugin(out FakeGoDaddyServer server, Dictionary<string, string?> settings)
    {
        server = new FakeGoDaddyServer(GoDaddyHarness.Key, GoDaddyHarness.Secret);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(pair => KeyPrefix + pair.Key, pair => pair.Value))
            .Build();
        return new GoDaddyRegistrarPlugin(
            configuration,
            new RecordingLogger<GoDaddyRegistrarPlugin>(),
            new FakeTransport(server),
            GoDaddyHarness.Deadline,
            new FakeTimeProvider(GoDaddyHarness.Now));
    }

    /// <summary>Builds the saved settings of the account the fake accepts.</summary>
    /// <param name="consentAddress">The saved consent address, or <see langword="null"/> when none is saved.</param>
    /// <param name="testMode">The saved test mode text, or <see langword="null"/> when none is saved.</param>
    /// <returns>The settings.</returns>
    private static Dictionary<string, string?> Saved(string? consentAddress, string? testMode)
    {
        return new Dictionary<string, string?>
        {
            [GoDaddyConfigKeys.ApiKey] = GoDaddyHarness.Key,
            [GoDaddyConfigKeys.ApiSecret] = GoDaddyHarness.Secret,
            [GoDaddyConfigKeys.ConsentAddress] = consentAddress,
            [GoDaddyConfigKeys.TestMode] = testMode,
        };
    }

    /// <summary>A production account that works, with a usable consent address, is healthy.</summary>
    [Fact]
    public async Task GetStatus_ProductionAccountThatWorks_IsHealthy()
    {
        var plugin = Plugin(out var server, Saved(GoDaddyHarness.ConsentAddress, null));

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        Assert.Equal(GoDaddyStatusReports.Live, report.Detail);
        Assert.Equal("/v1/domains?limit=1", Assert.Single(server.Requests).PathAndQuery);
    }

    /// <summary>A working account in test mode is degraded and the detail says no real domain is registered.</summary>
    [Fact]
    public async Task GetStatus_TestMode_IsDegradedWithAWarning()
    {
        var plugin = Plugin(out _, Saved(GoDaddyHarness.ConsentAddress, "true"));

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Degraded, report.Health);
        Assert.Equal(GoDaddyStatusReports.TestEnvironment, report.Detail);
    }

    /// <summary>
    /// A key pair that works with no usable consent address is degraded with a sentence of its own, because every
    /// purchase would be refused.
    /// </summary>
    /// <param name="consentAddress">The saved consent address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-address")]
    [InlineData("203.0.113")]
    public async Task GetStatus_NoUsableConsentAddress_IsDegradedWithItsOwnMessage(string? consentAddress)
    {
        var plugin = Plugin(out _, Saved(consentAddress, null));

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Degraded, report.Health);
        Assert.Equal(GoDaddyStatusReports.ConsentAddressMissing, report.Detail);
    }

    /// <summary>Missing credentials are unavailable and nothing is sent.</summary>
    [Fact]
    public async Task GetStatus_NothingSaved_IsUnavailableWithoutARequest()
    {
        var plugin = Plugin(out var server, new Dictionary<string, string?>());

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Equal(GoDaddyStatusReports.NotConfigured, report.Detail);
        Assert.Empty(server.Requests);
    }

    /// <summary>
    /// A refused key pair is unavailable, the detail names the account size limit as the other cause, and it does not
    /// repeat the credentials.
    /// </summary>
    [Fact]
    public async Task GetStatus_RefusedKeyPair_NamesTheAccountLimitAndRevealsNoSecret()
    {
        var settings = Saved(GoDaddyHarness.ConsentAddress, null);
        settings[GoDaddyConfigKeys.ApiSecret] = "wrong-secret";
        var plugin = Plugin(out _, settings);

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Equal(GoDaddyStatusReports.AccessDenied, report.Detail);
        Assert.Contains("enough domains", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("wrong-secret", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(GoDaddyHarness.Key, report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A GoDaddy that does not answer is unavailable, not an exception.</summary>
    [Fact]
    public async Task GetStatus_Unreachable_IsUnavailable()
    {
        var plugin = Plugin(out var server, Saved(GoDaddyHarness.ConsentAddress, null));
        server.Interceptor = _ => ScriptedHandler.Reply(HttpStatusCode.ServiceUnavailable, "down");

        var report = await plugin.GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Equal(GoDaddyStatusReports.Unreachable, report.Detail);
    }

    /// <summary>The plugin offers the status interface the Integrations page looks for.</summary>
    [Fact]
    public void Plugin_ImplementsThePluginStatusInterface()
    {
        Assert.True(typeof(IPluginStatus).IsAssignableFrom(typeof(GoDaddyRegistrarPlugin)));
    }
}
