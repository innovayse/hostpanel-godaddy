using System.Net;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>
/// Registering a domain: the state is read first, the consent is complete, and every refusal has its reason.
/// </summary>
public sealed class GoDaddyRegistrationTests
{
    /// <summary>The domain the tests register.</summary>
    private const string Name = "example.com";

    /// <summary>The address of the buyer the host sends with the agreement. A documentation address.</summary>
    private const string BuyerAddress = "198.51.100.7";

    /// <summary>Builds a registration.</summary>
    /// <param name="harness">The harness that holds the account.</param>
    /// <param name="years">The period.</param>
    /// <param name="privacy">Whether privacy is bought.</param>
    /// <param name="nameservers">The nameservers.</param>
    /// <param name="name">The domain name.</param>
    /// <returns>The context.</returns>
    private static RegistrarRegisterContext Register(
        GoDaddyHarness harness,
        int years = 1,
        bool privacy = false,
        IReadOnlyList<string>? nameservers = null,
        string name = Name)
    {
        return new RegistrarRegisterContext(
            harness.Connection(),
            name,
            years,
            privacy,
            true,
            nameservers ?? [],
            FakeContacts.Host());
    }

    /// <summary>
    /// A domain the account already holds is the earlier attempt: nothing is bought and nothing else is read.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_DomainTheAccountHolds_IsAlreadyAppliedAndNothingIsBought()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);

        var result = await harness.Plugin.RegisterAsync(Register(harness), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(Name, result.Value?.RegistrarRef);
        Assert.False(result.Value?.RequiresPolling);
        Assert.Empty(harness.Server.Changes);
        Assert.Single(harness.Server.Requests);
    }

    /// <summary>A held domain whose order failed is refused, not reported as done, and nothing is bought.</summary>
    [Fact]
    public async Task RegisterAsync_HeldDomainThatFailed_IsRefused()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name, domain => domain.Status = "FAILED_REGISTRATION");

        var result = await harness.Plugin.RegisterAsync(Register(harness), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>
    /// A free domain is bought once, with a complete consent, and the order polls until the domain is active.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_FreeDomain_SendsACompleteConsentAndReturnsAPollingOrder()
    {
        var harness = new GoDaddyHarness();

        var context = Register(harness, 2, true, ["NS1.Example.net."]);
        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(Name, result.Value?.RegistrarRef);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Null(result.Value?.ExpiresAt);
        var agreements = harness.Server.Requests.Single(
            request => request.PathAndQuery.StartsWith("/v1/domains/agreements", StringComparison.Ordinal));
        Assert.Equal("/v1/domains/agreements?tlds=com&privacy=true&forTransfer=false", agreements.PathAndQuery);
        var purchase = JsonNode.Parse(Assert.Single(harness.Server.Changes).Body);
        Assert.Equal("2026-11-12T10:00:00Z", (string?)purchase?["consent"]?["agreedAt"]);
        Assert.Equal(GoDaddyHarness.ConsentAddress, (string?)purchase?["consent"]?["agreedBy"]);
        Assert.Equal(2, purchase?["consent"]?["agreementKeys"]?.AsArray().Count);
        Assert.Equal("ns1.example.net", (string?)purchase?["nameServers"]?[0]);
        Assert.Equal(2, (int?)purchase?["period"]);
        Assert.True((bool?)purchase?["privacy"]);
        Assert.True((bool?)purchase?["renewAuto"]);
    }

    /// <summary>
    /// A registration that was bought and whose answer was lost is found by the retry and bought only once.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_AnswerLostAfterThePurchase_RetryFindsTheDomainAndDoesNotBuyAgain()
    {
        var harness = new GoDaddyHarness();
        harness.Server.LoseAnswerWhen = request => request.PathAndQuery == "/v1/domains/purchase";

        await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => harness.Plugin.RegisterAsync(Register(harness), CancellationToken.None));
        var retry = await harness.Plugin.RegisterAsync(Register(harness), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Single(harness.Server.Changes, request => request.PathAndQuery == "/v1/domains/purchase");
    }

    /// <summary>
    /// Rate limiting on the purchase throws and the plugin does not send the purchase again by itself.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_RateLimited_ThrowsAndDoesNotRetryByItself()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = request => request.PathAndQuery == "/v1/domains/purchase"
            ? ScriptedHandler.Reply(
                HttpStatusCode.TooManyRequests,
                "{\"code\":\"TOO_MANY_REQUESTS\",\"retryAfterSec\":5}")
            : null;

        var thrown = await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => harness.Plugin.RegisterAsync(Register(harness), CancellationToken.None));

        Assert.Contains("HTTP 429", thrown.Message, StringComparison.Ordinal);
        Assert.Single(harness.Server.Requests, request => request.PathAndQuery == "/v1/domains/purchase");
    }

    /// <summary>A purchase answered with success but without an order is not a success: the call throws.</summary>
    [Fact]
    public async Task RegisterAsync_SuccessWithoutAnOrder_Throws()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = request => request.PathAndQuery == "/v1/domains/purchase"
            ? ScriptedHandler.Reply(HttpStatusCode.OK, "{}")
            : null;

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => harness.Plugin.RegisterAsync(Register(harness), CancellationToken.None));
    }

    /// <summary>The refusals of GoDaddy become the reasons of the contract.</summary>
    [Fact]
    public async Task RegisterAsync_RefusalsOfGoDaddy_BecomeTheReasonsOfTheContract()
    {
        var taken = new GoDaddyHarness();
        taken.Server.TakenNames.Add(Name);
        var poor = new GoDaddyHarness();
        poor.Server.OutOfFunds = true;
        var declined = new GoDaddyHarness();
        declined.Server.Interceptor = request => request.PathAndQuery == "/v1/domains/purchase"
            ? ScriptedHandler.Reply(HttpStatusCode.UnprocessableEntity, "{\"code\":\"BILLING_DECLINED\"}")
            : null;
        var rejected = new GoDaddyHarness();
        rejected.Server.Interceptor = request => request.PathAndQuery == "/v1/domains/purchase"
            ? ScriptedHandler.Reply(
                HttpStatusCode.UnprocessableEntity,
                "{\"code\":\"INVALID_BODY\",\"fields\":[{\"path\":\"contactAdmin.phone\"}]}")
            : null;
        var conflict = new GoDaddyHarness();
        conflict.Server.Interceptor = request => request.PathAndQuery == "/v1/domains/purchase"
            ? ScriptedHandler.Reply(HttpStatusCode.Conflict, "{}")
            : null;

        var takenResult = await taken.Plugin.RegisterAsync(Register(taken), CancellationToken.None);
        var poorResult = await poor.Plugin.RegisterAsync(Register(poor), CancellationToken.None);
        var declinedResult = await declined.Plugin.RegisterAsync(Register(declined), CancellationToken.None);
        var rejectedResult = await rejected.Plugin.RegisterAsync(Register(rejected), CancellationToken.None);
        var conflictResult = await conflict.Plugin.RegisterAsync(Register(conflict), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, takenResult.Reason);
        Assert.Equal(RegistrarRefusalReason.InsufficientFunds, poorResult.Reason);
        Assert.Equal(RegistrarRefusalReason.InsufficientFunds, declinedResult.Reason);
        Assert.Equal(RegistrarRefusalReason.ContactInvalid, rejectedResult.Reason);
        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, conflictResult.Reason);
    }

    /// <summary>
    /// A refusal with a code the error guide does not name, including the codes of an earlier API, is not reported as a
    /// refusal: the purchase throws, so the host retries and the state is read again.
    /// </summary>
    /// <param name="code">The code in the body.</param>
    [Theory]
    [InlineData("SOMETHING_NEW")]
    [InlineData("UNAVAILABLE_DOMAIN")]
    [InlineData("DUPLICATE_DOMAIN")]
    [InlineData("UNAVAILABLE_TLD")]
    public async Task RegisterAsync_RefusalWithAnUndocumentedCode_Throws(string code)
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = request => request.PathAndQuery == "/v1/domains/purchase"
            ? ScriptedHandler.Reply(HttpStatusCode.UnprocessableEntity, "{\"code\":\"" + code + "\"}")
            : null;

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => harness.Plugin.RegisterAsync(Register(harness), CancellationToken.None));
    }

    /// <summary>An input that can be refused without asking GoDaddy is refused before anything is sent.</summary>
    [Fact]
    public async Task RegisterAsync_BadInput_IsRefusedBeforeAnythingIsSent()
    {
        var harness = new GoDaddyHarness();
        var plugin = harness.Plugin;
        var incompleteContact = FakeContacts.Host() with { Email = string.Empty };
        var noState = FakeContacts.Host() with { State = string.Empty };
        var noPostalCode = FakeContacts.Host() with { PostalCode = " " };

        var badName = await plugin.RegisterAsync(Register(harness, name: "not a domain"), CancellationToken.None);
        var tooShort = await plugin.RegisterAsync(Register(harness, 0), CancellationToken.None);
        var tooLong = await plugin.RegisterAsync(Register(harness, 11), CancellationToken.None);
        var badServer = await plugin.RegisterAsync(
            Register(harness, nameservers: ["bad name"]),
            CancellationToken.None);
        var contact = await plugin.RegisterAsync(
            Register(harness) with { Contact = incompleteContact },
            CancellationToken.None);

        var stateless = await plugin.RegisterAsync(
            Register(harness) with { Contact = noState },
            CancellationToken.None);
        var postless = await plugin.RegisterAsync(
            Register(harness) with { Contact = noPostalCode },
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, badName.Reason);
        Assert.Equal(RegistrarRefusalReason.ContactInvalid, stateless.Reason);
        Assert.Equal(RegistrarRefusalReason.ContactInvalid, postless.Reason);
        Assert.Equal(RegistrarRefusalReason.Other, tooShort.Reason);
        Assert.Equal(RegistrarRefusalReason.Other, tooLong.Reason);
        Assert.Equal(RegistrarRefusalReason.NameserverInvalid, badServer.Reason);
        Assert.Equal(RegistrarRefusalReason.ContactInvalid, contact.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// An account without a usable consent address cannot register while the host sends no agreement, and nothing is
    /// sent. This is the fallback that goes when every host sends the agreement. The reason is the generic one,
    /// because access is reserved for credentials and the contract has no reason for a missing setting.
    /// </summary>
    /// <param name="address">The saved address, or null.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("203.0.113")]
    [InlineData("not an address")]
    public async Task RegisterAsync_NoUsableConsentAddress_IsRefusedWithTheGenericReason(string? address)
    {
        var harness = new GoDaddyHarness();
        var connection = harness.Connection() with { ClientIp = address };
        var context = Register(harness) with { Connection = connection };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>An account whose key pair is unusable is still refused for access, ahead of the address.</summary>
    [Fact]
    public async Task RegisterAsync_NoKeyPair_IsRefusedForAccess()
    {
        var harness = new GoDaddyHarness();
        var connection = harness.Connection() with { AccountName = null, ClientIp = null };
        var context = Register(harness) with { Connection = connection };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// The address and the time of the buyer's acceptance are the consent, and the address the operator saved is not
    /// used while the host sends them. The address of the buyer is in no log line.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_AgreementOfTheBuyer_IsTheConsentInPlaceOfTheSavedAddress()
    {
        var harness = new GoDaddyHarness();
        var acceptedAt = new DateTimeOffset(2026, 11, 12, 9, 30, 15, TimeSpan.Zero);
        var agreement = new RegistrarAgreement(BuyerAddress, acceptedAt);

        var result = await harness.Plugin.RegisterAsync(
            Register(harness) with { Agreement = agreement },
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var purchase = JsonNode.Parse(Assert.Single(harness.Server.Changes).Body);
        Assert.Equal(BuyerAddress, (string?)purchase?["consent"]?["agreedBy"]);
        Assert.Equal("2026-11-12T09:30:15Z", (string?)purchase?["consent"]?["agreedAt"]);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain(BuyerAddress, entry.Message, StringComparison.Ordinal));
    }

    /// <summary>An account that saved no address can sell when the host sends the address of the buyer.</summary>
    [Fact]
    public async Task RegisterAsync_AgreementOfTheBuyerAndNoSavedAddress_Registers()
    {
        var harness = new GoDaddyHarness();
        var context = Register(harness) with
        {
            Connection = harness.Connection() with { ClientIp = null },
            Agreement = new RegistrarAgreement(BuyerAddress, GoDaddyHarness.Now),
        };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
    }

    /// <summary>
    /// An address of the buyer that is not a full IP address is refused and nothing is sent, and the saved address is
    /// never put in its place.
    /// </summary>
    /// <param name="address">The address the host sent.</param>
    [Theory]
    [InlineData("")]
    [InlineData("198.51.100")]
    [InlineData("not an address")]
    public async Task RegisterAsync_AgreementWithAnUnusableAddress_IsRefusedAndNothingIsSent(string address)
    {
        var harness = new GoDaddyHarness();
        var context = Register(harness) with { Agreement = new RegistrarAgreement(address, GoDaddyHarness.Now) };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A contact of another role is sent in its own role, and the other roles keep the registrant.</summary>
    [Fact]
    public async Task RegisterAsync_RoleContacts_AreSentInTheirOwnRoles()
    {
        var harness = new GoDaddyHarness();
        var admin = FakeContacts.Host("Ada", "Admin", "ada@example.test");
        var billing = FakeContacts.Host("Bill", "Biller", "bill@example.test");
        var context = Register(harness) with { RoleContacts = new RegistrarRoleContacts(admin, null, billing) };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var purchase = JsonNode.Parse(Assert.Single(harness.Server.Changes).Body);
        Assert.Equal("Ada", (string?)purchase?["contactAdmin"]?["nameFirst"]);
        Assert.Equal("Bill", (string?)purchase?["contactBilling"]?["nameFirst"]);
        Assert.Equal("Jane", (string?)purchase?["contactRegistrant"]?["nameFirst"]);
        Assert.Equal("Jane", (string?)purchase?["contactTech"]?["nameFirst"]);
    }

    /// <summary>A contact of another role that is incomplete is refused before anything is sent.</summary>
    [Fact]
    public async Task RegisterAsync_IncompleteRoleContact_IsRefusedAndNothingIsSent()
    {
        var harness = new GoDaddyHarness();
        var technical = FakeContacts.Host() with { Phone = " " };
        var context = Register(harness) with { RoleContacts = new RegistrarRoleContacts(null, technical, null) };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.ContactInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A registration that needs attributes of the registry is refused, not bought without them, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task RegisterAsync_ExtendedAttributes_AreRefusedAndNothingIsSent()
    {
        var harness = new GoDaddyHarness();
        var context = Register(harness) with
        {
            ExtendedAttributes = new Dictionary<string, string> { ["companyNumber"] = "12345678" },
        };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The availability of a free domain is true, of a held domain false, and a bad name is refused.</summary>
    [Fact]
    public async Task CheckAvailabilityAsync_FreeHeldAndBadNames_AreAnsweredApart()
    {
        var harness = new GoDaddyHarness();
        harness.Hold("held.com");

        var free = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(harness.Connection(), "Free.com"),
            CancellationToken.None);
        var held = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(harness.Connection(), "held.com"),
            CancellationToken.None);
        var bad = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(harness.Connection(), "bad name"),
            CancellationToken.None);

        Assert.True(free.Value?.IsAvailable);
        Assert.False(held.Value?.IsAvailable);
        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, bad.Reason);
        Assert.Equal(2, harness.Server.Requests.Count);
    }

    /// <summary>
    /// A refusal with a code the error guide does not name is not reported as a refusal: the check throws, so the host
    /// retries instead of acting on a guess.
    /// </summary>
    [Fact]
    public async Task CheckAvailabilityAsync_CodeTheErrorGuideDoesNotName_Throws()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = _ => ScriptedHandler.Reply(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"UNAVAILABLE_TLD\"}");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => harness.Plugin.CheckAvailabilityAsync(
                new RegistrarAvailabilityContext(harness.Connection(), Name),
                CancellationToken.None));
    }
}
