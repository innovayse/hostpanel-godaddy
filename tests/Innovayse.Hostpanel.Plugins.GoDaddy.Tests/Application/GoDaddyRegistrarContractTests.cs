using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>
/// The promises of the SDK's registrar contract that a compiler cannot see, checked against a fake GoDaddy with the
/// checks the SDK ships for exactly this: repeats are safe, reads answer values, an unknown domain is not found.
/// </summary>
public sealed class GoDaddyRegistrarContractTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>Counts the changes that were sent to one address.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="pathAndQuery">The address.</param>
    /// <returns>How many times the address was called with the method.</returns>
    private static int Calls(GoDaddyHarness harness, HttpMethod method, string pathAndQuery)
    {
        return harness.Server.Requests.Count(
            request => request.Method == method && request.PathAndQuery == pathAndQuery);
    }

    /// <summary>A registration repeated three times buys the domain once and keeps the reference.</summary>
    [Fact]
    public async Task RegisterAsync_Repeated_BuysOnceAndKeepsTheReference()
    {
        var harness = new GoDaddyHarness();
        var context = new RegistrarRegisterContext(
            harness.Connection(),
            Name,
            1,
            false,
            false,
            [],
            FakeContacts.Host());

        var first = await RegistrarContract.AssertRegisterIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(Name, first.Value?.RegistrarRef);
        Assert.Equal(1, Calls(harness, HttpMethod.Post, "/v1/domains/purchase"));
    }

    /// <summary>A transfer repeated three times is bought once and keeps the reference.</summary>
    [Fact]
    public async Task TransferAsync_Repeated_BuysOnceAndKeepsTheReference()
    {
        var harness = new GoDaddyHarness();
        var context = new RegistrarTransferContext(harness.Connection(), Name, "AUTH-1", false, FakeContacts.Host());

        var first = await RegistrarContract.AssertTransferIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.True(first.Value?.RequiresPolling);
        Assert.Equal(1, Calls(harness, HttpMethod.Post, "/v1/domains/example.com/transfer"));
    }

    /// <summary>A renewal repeated three times renews once, through the expiry the host holds.</summary>
    [Fact]
    public async Task RenewAsync_Repeated_RenewsOnceThroughTheExpiry()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), 1, domain.Expires);

        var first = await RegistrarContract.AssertRenewIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Calls(harness, HttpMethod.Post, "/v1/domains/example.com/renew"));
        Assert.Equal(new DateTimeOffset(2028, 1, 1, 0, 0, 0, TimeSpan.Zero), domain.Expires);
    }

    /// <summary>Preparing an outgoing transfer repeated three times unlocks the domain once.</summary>
    [Fact]
    public async Task InitiateOutgoingTransferAsync_Repeated_UnlocksOnce()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);

        await RegistrarContract.AssertInitiateOutgoingTransferIsIdempotentAsync(
            harness.Plugin,
            harness.ContextOf(Name));

        Assert.False(domain.Locked);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>Setting the nameservers repeated three times sends the change once.</summary>
    [Fact]
    public async Task SetNameserversAsync_Repeated_ChangesOnce()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);
        var context = new RegistrarNameserversContext(
            harness.Connection(),
            harness.DomainOf(Name),
            ["ns1.example.net", "ns2.example.net"]);

        await RegistrarContract.AssertSetNameserversIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(new[] { "ns1.example.net", "ns2.example.net" }, domain.Nameservers);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>The two switches the API offers, repeated three times each, change the domain once.</summary>
    [Fact]
    public async Task TheSwitches_Repeated_ChangeOnce()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);
        var on = new RegistrarFlagContext(harness.Connection(), harness.DomainOf(Name), true);
        var off = new RegistrarFlagContext(harness.Connection(), harness.DomainOf(Name), false);

        await RegistrarContract.AssertSetAutoRenewIsIdempotentAsync(harness.Plugin, on);
        await RegistrarContract.AssertSetRegistrarLockIsIdempotentAsync(harness.Plugin, off);

        Assert.True(domain.RenewAuto);
        Assert.False(domain.Locked);
        Assert.Equal(2, harness.Server.Changes.Count);
    }

    /// <summary>Replacing the contact repeated three times sends the change once.</summary>
    [Fact]
    public async Task SetContactAsync_Repeated_ChangesOnce()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var contact = FakeContacts.Host("Max", "Mustermann", "max@example.test");
        var context = new RegistrarContactContext(harness.Connection(), harness.DomainOf(Name), contact);

        await RegistrarContract.AssertSetContactIsIdempotentAsync(harness.Plugin, context);

        Assert.Single(harness.Server.Changes);
    }

    /// <summary>Adding, updating and deleting a record repeated three times each change the zone once.</summary>
    [Fact]
    public async Task TheDnsChanges_Repeated_ChangeTheZoneOnce()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var added = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 600, null);
        var updated = added with { Value = "192.0.2.2" };
        var gone = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "note", "hello", 600, null);
        harness.Server.ZoneOf(Name).Add(new FakeRecord("TXT", "note", "hello", 600));
        var domain = harness.DomainOf(Name);

        await RegistrarContract.AssertAddDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordContext(harness.Connection(), domain, added));
        await RegistrarContract.AssertUpdateDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordUpdateContext(harness.Connection(), domain, added, updated));
        await RegistrarContract.AssertDeleteDnsRecordIsIdempotentAsync(
            harness.Plugin,
            new RegistrarDnsRecordRemovalContext(harness.Connection(), domain, gone));

        var zone = harness.Server.ZoneOf(Name);
        Assert.Equal(new FakeRecord("A", "www", "192.0.2.2", 600), Assert.Single(zone));
        Assert.Equal(3, harness.Server.Changes.Count);
    }

    /// <summary>Every read of a domain the account holds answers a value.</summary>
    [Fact]
    public async Task TheReads_OfAHeldDomain_AnswerValues()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        harness.Server.ZoneOf(Name).Add(new FakeRecord("A", "@", "192.0.2.1", 600));

        await RegistrarContract.AssertReadsAnswerValuesAsync(harness.Plugin, harness.ContextOf(Name));
    }

    /// <summary>
    /// Every optional read the plugin implements, the list of the domains and the suggestions, answers a value.
    /// </summary>
    [Fact]
    public async Task TheOptionalReads_OfAHeldDomain_AnswerValues()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);

        await RegistrarContract.AssertOptionalReadsAnswerValuesAsync(harness.Plugin, harness.ContextOf(Name));
    }

    /// <summary>Every operation answers not found, or not supported, for a domain the account does not hold.</summary>
    [Fact]
    public async Task EveryOperation_OnAnUnknownDomain_IsNotFoundOrNotSupported()
    {
        var harness = new GoDaddyHarness();

        await RegistrarContract.AssertUnknownDomainIsNotFoundAsync(
            harness.Plugin,
            harness.ContextOf("unknown.example.test"));
    }

    /// <summary>
    /// Cancelling an incoming transfer is not supported, whatever the domain: the v1 API has no such call, and the v2
    /// call needs a customer id the connection does not carry. Nothing is sent.
    /// </summary>
    [Fact]
    public async Task CancelTransferAsync_AnyDomain_IsNotSupportedAndSendsNothing()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);

        var result = await harness.Plugin.CancelTransferAsync(harness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// The price list of the top level domains is not supported: the list of top level domains carries no prices.
    /// Nothing is sent.
    /// </summary>
    [Fact]
    public async Task GetTldPricingAsync_AnyAccount_IsNotSupportedAndSendsNothing()
    {
        var harness = new GoDaddyHarness();

        var result = await harness.Plugin.GetTldPricingAsync(
            new RegistrarPricingContext(harness.Connection()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The connection test answers instead of throwing, for a good key pair and for a wrong secret.</summary>
    [Fact]
    public async Task TestConnectionAsync_GoodAndWrongKeyPair_AnswersInsteadOfThrowing()
    {
        var harness = new GoDaddyHarness();
        var wrong = harness.Connection() with { ApiKey = "wrong-secret" };

        var good = await RegistrarContract.AssertTestConnectionAnswersAsync(
            harness.Plugin,
            new RegistrarTestConnectionContext(harness.Connection()));
        var refused = await RegistrarContract.AssertTestConnectionAnswersAsync(
            harness.Plugin,
            new RegistrarTestConnectionContext(wrong));

        Assert.Equal(PanelConnectionOutcome.Connected, good.Outcome);
        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, refused.Outcome);
    }
}
