using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>
/// Production and the OTE test environment never mix: an operation reaches one host or it is refused unsent.
/// </summary>
public sealed class GoDaddyEnvironmentTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>Runs a few operations of different kinds against the fake with one connection.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="connection">The account.</param>
    /// <returns>A task that completes when the operations were run.</returns>
    private static async Task RunSomeOperationsAsync(GoDaddyHarness harness, RegistrarConnection connection)
    {
        var domain = harness.DomainOf(Name);
        await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, "free.com"),
            CancellationToken.None);
        await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(connection, "free.com", 1, false, false, [], FakeContacts.Host()),
            CancellationToken.None);
        await harness.Plugin.RenewAsync(new RegistrarRenewContext(connection, domain, 1, null), CancellationToken.None);
        await harness.Plugin.SetRegistrarLockAsync(
            new RegistrarFlagContext(connection, domain, false),
            CancellationToken.None);
        await harness.Plugin.GetDnsRecordsAsync(new RegistrarDomainContext(connection, domain), CancellationToken.None);
        await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(connection),
            CancellationToken.None);
    }

    /// <summary>With the test mode on, every request goes to the OTE host and none to production.</summary>
    [Fact]
    public async Task Operations_TestModeOn_ReachOnlyTheOteHost()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);

        await RunSomeOperationsAsync(harness, harness.Connection(true));

        Assert.NotEmpty(harness.Server.Requests);
        Assert.All(harness.Server.Requests, request => Assert.Equal(GoDaddyEndpoints.OteHost, request.Host));
    }

    /// <summary>With the test mode off, every request goes to the production host and none to the OTE host.</summary>
    [Fact]
    public async Task Operations_TestModeOff_ReachOnlyTheProductionHost()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);

        await RunSomeOperationsAsync(harness, harness.Connection(false));

        Assert.NotEmpty(harness.Server.Requests);
        Assert.All(harness.Server.Requests, request => Assert.Equal(GoDaddyEndpoints.ProductionHost, request.Host));
    }

    /// <summary>A test mode that is on with the production address saved sends nothing at all.</summary>
    [Fact]
    public async Task Operations_TestModeOnWithTheProductionAddress_SendNothing()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var connection = harness.Connection(true) with { ApiUrl = "https://api.godaddy.com" };

        await RunSomeOperationsAsync(harness, connection);

        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A test mode that is off with the OTE address saved sends nothing at all.</summary>
    [Fact]
    public async Task Operations_TestModeOffWithTheOteAddress_SendNothing()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var connection = harness.Connection(false) with { ApiUrl = "https://api.ote-godaddy.com" };

        await RunSomeOperationsAsync(harness, connection);

        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The refusal for a mixed connection is the same as for an account that is not configured.</summary>
    [Fact]
    public async Task Operations_MixedConnection_AreRefusedForAccess()
    {
        var harness = new GoDaddyHarness();
        var connection = harness.Connection(true) with { ApiUrl = "https://api.godaddy.com" };

        var availability = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(connection, Name),
            CancellationToken.None);
        var test = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(connection),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, availability.Reason);
        Assert.Equal(PanelConnectionOutcome.NotConfigured, test.Outcome);
    }
}
