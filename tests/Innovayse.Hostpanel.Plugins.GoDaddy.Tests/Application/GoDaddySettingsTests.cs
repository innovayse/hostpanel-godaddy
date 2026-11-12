using System.Net;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>
/// The operations on the settings of a domain: each reads first, and each answers an unchanged state as applied.
/// </summary>
public sealed class GoDaddySettingsTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>Builds the context of a switch.</summary>
    /// <param name="harness">The harness that holds the account.</param>
    /// <param name="enabled">The wanted state.</param>
    /// <returns>The context.</returns>
    private static RegistrarFlagContext Flag(GoDaddyHarness harness, bool enabled)
    {
        return new RegistrarFlagContext(harness.Connection(), harness.DomainOf(Name), enabled);
    }

    /// <summary>A locked domain is unlocked, and one that is not locked is left alone.</summary>
    [Fact]
    public async Task InitiateOutgoingTransferAsync_LockedAndUnlocked_UnlocksOnlyTheLockedOne()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);

        var first = await harness.Plugin.InitiateOutgoingTransferAsync(harness.ContextOf(Name), CancellationToken.None);
        var second = await harness.Plugin.InitiateOutgoingTransferAsync(
            harness.ContextOf(Name),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.False(domain.Locked);
        Assert.Equal("{\"locked\":false}", Assert.Single(harness.Server.Changes).Body);
    }

    /// <summary>The authorization code is read from the domain, and its printed form hides it.</summary>
    [Fact]
    public async Task GetEppCodeAsync_Domain_AnswersTheCodeAndHidesItWhenPrinted()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name, domain => domain.AuthCode = "EPP-SECRET-1");

        var result = await harness.Plugin.GetEppCodeAsync(harness.ContextOf(Name), CancellationToken.None);

        Assert.Equal("EPP-SECRET-1", result.Value?.Code);
        RegistrarContract.AssertHidesSecrets(result, "EPP-SECRET-1");
    }

    /// <summary>
    /// A domain with no code to show is refused as not transferable, not reported as having an empty code.
    /// </summary>
    [Fact]
    public async Task GetEppCodeAsync_NoCode_IsRefusedAsNotTransferable()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name, domain => domain.AuthCode = null);

        var result = await harness.Plugin.GetEppCodeAsync(harness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.TransferNotAllowed, result.Reason);
    }

    /// <summary>New nameservers are sent, and the same servers in another order and case are already applied.</summary>
    [Fact]
    public async Task SetNameserversAsync_NewAndSameServers_SendsOnlyTheChange()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);
        var change = new RegistrarNameserversContext(
            harness.Connection(),
            harness.DomainOf(Name),
            ["NS2.Example.net", "ns1.example.net."]);

        var first = await harness.Plugin.SetNameserversAsync(change, CancellationToken.None);
        var reorder = new RegistrarNameserversContext(
            harness.Connection(),
            harness.DomainOf(Name),
            ["ns1.example.net", "ns2.example.net"]);
        var second = await harness.Plugin.SetNameserversAsync(reorder, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal(new[] { "ns2.example.net", "ns1.example.net" }, domain.Nameservers);
        Assert.Single(harness.Server.Changes);
    }

    /// <summary>An empty list, a bad name and a refused name are refused with the nameserver reason.</summary>
    [Fact]
    public async Task SetNameserversAsync_EmptyBadAndRefusedServers_AreRefusedAsNameserverInvalid()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var empty = new RegistrarNameserversContext(harness.Connection(), harness.DomainOf(Name), []);
        var bad = new RegistrarNameserversContext(harness.Connection(), harness.DomainOf(Name), ["bad name"]);
        var refused = new RegistrarNameserversContext(
            harness.Connection(),
            harness.DomainOf(Name),
            ["ns1.example.net"]);

        var emptyResult = await harness.Plugin.SetNameserversAsync(empty, CancellationToken.None);
        var badResult = await harness.Plugin.SetNameserversAsync(bad, CancellationToken.None);
        harness.Server.Interceptor = request => request.Method == HttpMethod.Patch
            ? ScriptedHandler.Reply(HttpStatusCode.UnprocessableEntity, "{\"code\":\"INVALID_BODY\"}")
            : null;
        var refusedResult = await harness.Plugin.SetNameserversAsync(refused, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.NameserverInvalid, emptyResult.Reason);
        Assert.Equal(RegistrarRefusalReason.NameserverInvalid, badResult.Reason);
        Assert.Equal(RegistrarRefusalReason.NameserverInvalid, refusedResult.Reason);
    }

    /// <summary>
    /// The automatic renewal and the lock are switched when they differ and left alone when they already agree.
    /// </summary>
    [Fact]
    public async Task TheSwitches_AutoRenewAndLock_ChangeOnlyWhenTheyDiffer()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);

        var renewOn = await harness.Plugin.SetAutoRenewAsync(Flag(harness, true), CancellationToken.None);
        var renewAgain = await harness.Plugin.SetAutoRenewAsync(Flag(harness, true), CancellationToken.None);
        var lockAlready = await harness.Plugin.SetRegistrarLockAsync(Flag(harness, true), CancellationToken.None);
        var lockOff = await harness.Plugin.SetRegistrarLockAsync(Flag(harness, false), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, renewOn.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, renewAgain.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, lockAlready.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, lockOff.Outcome);
        Assert.True(domain.RenewAuto);
        Assert.False(domain.Locked);
        Assert.Equal(2, harness.Server.Changes.Count);
    }

    /// <summary>
    /// Switching privacy on buys it with the agreements GoDaddy lists for privacy, accepted by the consent address.
    /// </summary>
    [Fact]
    public async Task SetWhoisPrivacyAsync_On_BuysPrivacyWithTheAgreements()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);

        var result = await harness.Plugin.SetWhoisPrivacyAsync(Flag(harness, true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(domain.Privacy);
        Assert.Contains(
            harness.Server.Requests,
            request => request.PathAndQuery == "/v1/domains/agreements?tlds=com&privacy=true&forTransfer=false");
        var purchase = Assert.Single(harness.Server.Changes);
        Assert.Equal("/v1/domains/example.com/privacy/purchase", purchase.PathAndQuery);
        var consent = JsonNode.Parse(purchase.Body)?["consent"];
        Assert.Equal(GoDaddyHarness.ConsentAddress, (string?)consent?["agreedBy"]);
        Assert.Equal("2026-11-12T10:00:00Z", (string?)consent?["agreedAt"]);
        Assert.Equal("DNPA", (string?)consent?["agreementKeys"]?[1]);
    }

    /// <summary>Switching privacy off cancels it, and switching it to the state it is in sends nothing.</summary>
    [Fact]
    public async Task SetWhoisPrivacyAsync_OffAndUnchanged_CancelsOnlyWhenOn()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name, held => held.Privacy = true);

        var unchanged = await harness.Plugin.SetWhoisPrivacyAsync(Flag(harness, true), CancellationToken.None);
        var off = await harness.Plugin.SetWhoisPrivacyAsync(Flag(harness, false), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, unchanged.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, off.Outcome);
        Assert.False(domain.Privacy);
        var change = Assert.Single(harness.Server.Changes);
        Assert.Equal(HttpMethod.Delete, change.Method);
    }

    /// <summary>Buying privacy without a consent address is refused with the generic reason, unsent.</summary>
    [Fact]
    public async Task SetWhoisPrivacyAsync_OnWithoutAConsentAddress_IsRefusedWithTheGenericReason()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var context = Flag(harness, true) with { Connection = harness.Connection() with { ClientIp = null } };

        var result = await harness.Plugin.SetWhoisPrivacyAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>The contact is read from the domain, and its printed form hides the personal data.</summary>
    [Fact]
    public async Task GetContactAsync_Domain_AnswersTheContactAndHidesItWhenPrinted()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);

        var result = await harness.Plugin.GetContactAsync(harness.ContextOf(Name), CancellationToken.None);

        Assert.Equal("jane.doe@example.test", result.Value?.Email);
        Assert.Equal("US", result.Value?.Country);
        RegistrarContract.AssertHidesSecrets(result, "jane.doe@example.test", "Jane", "1 Example Street", "+1.5550100");
    }

    /// <summary>A domain with no contact is not found, as the contract says.</summary>
    [Fact]
    public async Task GetContactAsync_NoContact_IsNotFound()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name, domain => domain.Registrant = null);

        var result = await harness.Plugin.GetContactAsync(harness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>The contact is replaced in all four roles, and the same contact again is already applied.</summary>
    [Fact]
    public async Task SetContactAsync_NewAndSameContact_SendsOnlyTheChange()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var contact = FakeContacts.Host("Max", "Mustermann", "max@example.test");
        var context = new RegistrarContactContext(harness.Connection(), harness.DomainOf(Name), contact);

        var first = await harness.Plugin.SetContactAsync(context, CancellationToken.None);
        var second = await harness.Plugin.SetContactAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        var body = JsonNode.Parse(Assert.Single(harness.Server.Changes).Body)?.AsObject();
        Assert.NotNull(body);
        Assert.Equal(4, body.Count);
        Assert.All(body, role => Assert.Equal("max@example.test", (string?)role.Value?["email"]));
    }

    /// <summary>
    /// An incomplete contact is refused before anything is sent, and a contact GoDaddy rejects is refused as invalid.
    /// </summary>
    [Fact]
    public async Task SetContactAsync_IncompleteAndRejectedContact_AreRefusedAsContactInvalid()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var missingPhone = FakeContacts.Host() with { Phone = " " };
        var other = FakeContacts.Host("Max", "Mustermann", "max@example.test");
        var incomplete = new RegistrarContactContext(harness.Connection(), harness.DomainOf(Name), missingPhone);
        var different = new RegistrarContactContext(harness.Connection(), harness.DomainOf(Name), other);

        var incompleteResult = await harness.Plugin.SetContactAsync(incomplete, CancellationToken.None);
        Assert.Empty(harness.Server.Requests);
        harness.Server.Interceptor = request => request.Method == HttpMethod.Patch
            ? ScriptedHandler.Reply(
                HttpStatusCode.UnprocessableEntity,
                "{\"code\":\"INVALID_BODY\",\"fields\":[{\"path\":\"contactRegistrant.phone\"}]}")
            : null;
        var rejectedResult = await harness.Plugin.SetContactAsync(different, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.ContactInvalid, incompleteResult.Reason);
        Assert.Equal(RegistrarRefusalReason.ContactInvalid, rejectedResult.Reason);
    }

    /// <summary>A name that cannot be a domain is not found, without asking GoDaddy.</summary>
    [Fact]
    public async Task ReadAndChange_NameThatCannotBeADomain_IsNotFoundWithoutAskingGoDaddy()
    {
        var harness = new GoDaddyHarness();
        var context = harness.ContextOf("../etc/passwd");

        var contact = await harness.Plugin.GetContactAsync(context, CancellationToken.None);
        var records = await harness.Plugin.GetDnsRecordsAsync(context, CancellationToken.None);
        var unlock = await harness.Plugin.InitiateOutgoingTransferAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, contact.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, records.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, unlock.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// An account whose address belongs to the other environment is refused for access, without a request.
    /// </summary>
    [Fact]
    public async Task EveryOperation_AccountOfTheWrongEnvironment_IsRefusedForAccessWithoutARequest()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var wrong = harness.Connection() with { ApiUrl = "https://api.ote-godaddy.com" };
        var context = new RegistrarDomainContext(wrong, harness.DomainOf(Name));

        var contact = await harness.Plugin.GetContactAsync(context, CancellationToken.None);
        var unlock = await harness.Plugin.InitiateOutgoingTransferAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, contact.Reason);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, unlock.Reason);
        Assert.Empty(harness.Server.Requests);
    }
}
