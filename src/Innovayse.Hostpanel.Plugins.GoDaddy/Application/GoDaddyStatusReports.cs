using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Application;

/// <summary>
/// Turns the answer of the connection test into the report the admin sees on the Integrations page. Unlike a refusal of
/// an operation, which the contract can only call access denied, a report has a sentence of its own, so a missing
/// consent address and an account GoDaddy does not open the Domains API to are named. A detail never carries a key, a
/// secret or a word GoDaddy wrote.
/// </summary>
internal static class GoDaddyStatusReports
{
    /// <summary>Says the production account works and the consent address is usable.</summary>
    public const string Live = "Connected to the GoDaddy production API.";

    /// <summary>Says the OTE account works.</summary>
    public const string TestEnvironment =
        "Connected to the GoDaddy OTE test environment, where no real domain is registered. "
        + "Switch test mode off to sell domains.";

    /// <summary>Says the key pair works and a purchase without the address of the buyer is refused.</summary>
    public const string ConsentAddressMissing =
        "Connected, but no consent IP address is saved, or it is not a full IPv4 or IPv6 address, "
        + "so every registration and transfer that comes without the address of the buyer is refused "
        + "until one is saved.";

    /// <summary>Says the key or the secret is missing or unusable, or the saved address is not the API's.</summary>
    public const string NotConfigured = "The API key or the API secret is not saved, or it is not usable.";

    /// <summary>Says GoDaddy refused the key pair, and names the other cause of that refusal.</summary>
    public const string AccessDenied =
        "GoDaddy refused the key pair. Check that it belongs to the right environment. GoDaddy also limits the Domains "
        + "API to accounts with enough domains, and refuses a smaller account whatever the key.";

    /// <summary>Says GoDaddy gave no usable answer.</summary>
    public const string Unreachable = "GoDaddy could not be reached or gave an answer the plugin cannot read.";

    /// <summary>Builds the report of a connection test.</summary>
    /// <param name="test">The answer of the connection test.</param>
    /// <param name="connection">The account the test ran with.</param>
    /// <returns>
    /// Healthy for a production account that works, degraded for one that works but cannot buy (no usable consent
    /// address) or that is the test environment, otherwise unavailable.
    /// </returns>
    public static PluginStatusReport From(PanelConnectionTestResult test, RegistrarConnection connection)
    {
        return test.Outcome switch
        {
            PanelConnectionOutcome.Connected => Connected(connection),
            PanelConnectionOutcome.NotConfigured => new PluginStatusReport(PluginHealth.Unavailable, NotConfigured),
            PanelConnectionOutcome.AuthenticationFailed =>
                new PluginStatusReport(PluginHealth.Unavailable, AccessDenied),
            _ => new PluginStatusReport(PluginHealth.Unavailable, Unreachable),
        };
    }

    /// <summary>Builds the report of an account that answered.</summary>
    /// <param name="connection">The account the test ran with.</param>
    /// <returns>The report, degraded when the account cannot buy or is the test environment.</returns>
    private static PluginStatusReport Connected(RegistrarConnection connection)
    {
        if (GoDaddyConnection.TryCreate(connection)?.ConsentAddress is null)
        {
            return new PluginStatusReport(PluginHealth.Degraded, ConsentAddressMissing);
        }

        return connection.TestMode
            ? new PluginStatusReport(PluginHealth.Degraded, TestEnvironment)
            : new PluginStatusReport(PluginHealth.Healthy, Live);
    }
}
