using System.Net;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Application;

/// <summary>Transferring in, renewing and asking whether an order has finished.</summary>
public sealed class GoDaddyTransferAndRenewalTests
{
    /// <summary>The domain the tests work on.</summary>
    private const string Name = "example.com";

    /// <summary>The authorization code the tests send. Made up.</summary>
    private const string EppCode = "EPP-SECRET-5150";

    /// <summary>The address of the buyer the host sends with the agreement. A documentation address.</summary>
    private const string BuyerAddress = "198.51.100.7";

    /// <summary>Builds a transfer.</summary>
    /// <param name="harness">The harness that holds the account.</param>
    /// <param name="code">The authorization code.</param>
    /// <returns>The context.</returns>
    private static RegistrarTransferContext Transfer(GoDaddyHarness harness, string code = EppCode)
    {
        return new RegistrarTransferContext(harness.Connection(), Name, code, true, FakeContacts.Host());
    }

    /// <summary>
    /// A transfer is bought once with the agreements for a transfer, the default period of one year and the code
    /// trimmed.
    /// </summary>
    [Fact]
    public async Task TransferAsync_NewDomain_SendsTheTransferWithItsAgreements()
    {
        var harness = new GoDaddyHarness();

        var context = Transfer(harness, "  " + EppCode + " ");
        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Contains(
            harness.Server.Requests,
            request => request.PathAndQuery == "/v1/domains/agreements?tlds=com&privacy=true&forTransfer=true");
        var body = JsonNode.Parse(Assert.Single(harness.Server.Changes).Body);
        Assert.Equal(EppCode, (string?)body?["authCode"]);
        Assert.Equal(1, (int?)body?["period"]);
        Assert.Equal(GoDaddyHarness.ConsentAddress, (string?)body?["consent"]?["agreedBy"]);
    }

    /// <summary>A domain the account already holds, with its transfer under way, is the earlier attempt.</summary>
    [Fact]
    public async Task TransferAsync_DomainTheAccountHolds_IsAlreadyAppliedAndStillPolling()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name, domain => domain.Status = "PENDING_TRANSFER_IN");

        var result = await harness.Plugin.TransferAsync(Transfer(harness), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A transfer that is complete is also the earlier attempt, and no longer polls.</summary>
    [Fact]
    public async Task TransferAsync_DomainThatIsActive_IsAlreadyAppliedAndDone()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);

        var result = await harness.Plugin.TransferAsync(Transfer(harness), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.False(result.Value?.RequiresPolling);
    }

    /// <summary>A blank code is refused before anything is sent.</summary>
    [Fact]
    public async Task TransferAsync_BlankCode_IsRefusedBeforeAnythingIsSent()
    {
        var harness = new GoDaddyHarness();

        var result = await harness.Plugin.TransferAsync(Transfer(harness, "  "), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.EppCodeInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A rejected body is refused with the generic reason, because no path of the authorization code is documented,
    /// and the code is in no log line and no result.
    /// </summary>
    [Fact]
    public async Task TransferAsync_RejectedBody_IsRefusedAndTheCodeIsNotLogged()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = request => request.Method == HttpMethod.Post
            ? ScriptedHandler.Reply(
                HttpStatusCode.UnprocessableEntity,
                "{\"code\":\"INVALID_BODY\",\"fields\":[{\"path\":\"authCode\",\"message\":\""
                + EppCode
                + " is wrong\"}]}")
            : null;

        var result = await harness.Plugin.TransferAsync(Transfer(harness), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain(EppCode, entry.Message, StringComparison.Ordinal));
        RegistrarContract.AssertHidesSecrets(result, EppCode);
    }

    /// <summary>The printed form of a transfer never shows the authorization code.</summary>
    [Fact]
    public void ToString_TransferContext_HidesTheCode()
    {
        var harness = new GoDaddyHarness();

        RegistrarContract.AssertHidesSecrets(Transfer(harness), EppCode);
    }

    /// <summary>The years of the transfer are the period GoDaddy is asked for.</summary>
    [Fact]
    public async Task TransferAsync_Years_AreSentAsThePeriod()
    {
        var harness = new GoDaddyHarness();

        var result = await harness.Plugin.TransferAsync(Transfer(harness) with { Years = 3 }, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var body = JsonNode.Parse(Assert.Single(harness.Server.Changes).Body);
        Assert.Equal(3, (int?)body?["period"]);
    }

    /// <summary>A period outside one to ten years is refused before anything is sent.</summary>
    /// <param name="years">The period.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task TransferAsync_PeriodOutsideOneToTen_IsRefusedBeforeAnythingIsSent(int years)
    {
        var harness = new GoDaddyHarness();

        var result = await harness.Plugin.TransferAsync(
            Transfer(harness) with { Years = years },
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// The address and the time of the buyer's acceptance are the consent of a transfer, in place of the saved address.
    /// </summary>
    [Fact]
    public async Task TransferAsync_AgreementOfTheBuyer_IsTheConsentInPlaceOfTheSavedAddress()
    {
        var harness = new GoDaddyHarness();
        var acceptedAt = new DateTimeOffset(2026, 11, 12, 9, 30, 15, TimeSpan.Zero);
        var context = Transfer(harness) with { Agreement = new RegistrarAgreement(BuyerAddress, acceptedAt) };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var body = JsonNode.Parse(Assert.Single(harness.Server.Changes).Body);
        Assert.Equal(BuyerAddress, (string?)body?["consent"]?["agreedBy"]);
        Assert.Equal("2026-11-12T09:30:15Z", (string?)body?["consent"]?["agreedAt"]);
    }

    /// <summary>A transfer with an address of the buyer that is unusable is refused and nothing is sent.</summary>
    [Fact]
    public async Task TransferAsync_AgreementWithAnUnusableAddress_IsRefusedAndNothingIsSent()
    {
        var harness = new GoDaddyHarness();
        var context = Transfer(harness) with { Agreement = new RegistrarAgreement("198.51.100", GoDaddyHarness.Now) };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A transfer without an agreement and without a saved address is refused and nothing is sent: the fallback needs
    /// the address the operator saved.
    /// </summary>
    [Fact]
    public async Task TransferAsync_NoAgreementAndNoSavedAddress_IsRefusedAndNothingIsSent()
    {
        var harness = new GoDaddyHarness();
        var context = Transfer(harness) with { Connection = harness.Connection() with { ClientIp = null } };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A contact of another role is sent in its own role in a transfer.</summary>
    [Fact]
    public async Task TransferAsync_RoleContacts_AreSentInTheirOwnRoles()
    {
        var harness = new GoDaddyHarness();
        var technical = FakeContacts.Host("Tess", "Tech", "tess@example.test");
        var context = Transfer(harness) with { RoleContacts = new RegistrarRoleContacts(null, technical, null) };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var body = JsonNode.Parse(Assert.Single(harness.Server.Changes).Body);
        Assert.Equal("Tess", (string?)body?["contactTech"]?["nameFirst"]);
        Assert.Equal("Jane", (string?)body?["contactAdmin"]?["nameFirst"]);
        Assert.Equal("Jane", (string?)body?["contactBilling"]?["nameFirst"]);
    }

    /// <summary>A transfer that needs attributes of the registry is refused, and nothing is sent.</summary>
    [Fact]
    public async Task TransferAsync_ExtendedAttributes_AreRefusedAndNothingIsSent()
    {
        var harness = new GoDaddyHarness();
        var context = Transfer(harness) with
        {
            ExtendedAttributes = new Dictionary<string, string> { ["companyNumber"] = "12345678" },
        };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A renewal is posted once and does not guess the new expiry.</summary>
    [Fact]
    public async Task RenewAsync_DomainThatIsDue_RenewsOnceAndReportsNoExpiryItDoesNotKnow()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), 2, domain.Expires);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value?.ExpiresAt);
        Assert.False(result.Value?.RequiresPolling);
        Assert.Equal("{\"period\":2}", Assert.Single(harness.Server.Changes).Body);
    }

    /// <summary>When the expiry already shows the renewal, nothing is sent and the order carries the expiry.</summary>
    [Fact]
    public async Task RenewAsync_ExpiryAlreadyPastTheRenewal_IsAlreadyAppliedAndNothingIsSent()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);
        var held = domain.Expires.AddYears(-1);
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), 1, held);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(domain.Expires, result.Value?.ExpiresAt);
        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A renewal whose answer was lost is not repeated by the retry, because the expiry shows it.</summary>
    [Fact]
    public async Task RenewAsync_AnswerLostAfterTheRenewal_RetryDoesNotRenewAgain()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), 1, domain.Expires);
        harness.Server.LoseAnswerWhen = request => request.PathAndQuery.EndsWith("/renew", StringComparison.Ordinal);

        await Assert.ThrowsAsync<GoDaddyUnavailableException>(
            () => harness.Plugin.RenewAsync(context, CancellationToken.None));
        var retry = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Single(harness.Server.Changes);
        Assert.Equal(new DateTimeOffset(2028, 1, 1, 0, 0, 0, TimeSpan.Zero), domain.Expires);
    }

    /// <summary>
    /// An expiry the host holds cannot be compared with a registrar that shows none, so the call throws.
    /// </summary>
    [Fact]
    public async Task RenewAsync_RegistrarShowsNoExpiry_Throws()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name);
        harness.Server.Interceptor = request => request.Method == HttpMethod.Get
            ? ScriptedHandler.Reply(HttpStatusCode.OK, "{\"status\":\"ACTIVE\"}")
            : null;
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), 1, domain.Expires);

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => harness.Plugin.RenewAsync(context, CancellationToken.None));

        Assert.Empty(harness.Server.Changes);
    }

    /// <summary>A period outside one to ten years is refused before anything is bought.</summary>
    /// <param name="years">The period.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task RenewAsync_PeriodOutsideOneToTen_IsRefusedWithoutBuying(int years)
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), years, null);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A renewal the account cannot pay for is refused with its reason, in the shape the error guide documents: a 422
    /// with the code of a missing payment profile or of a declined payment.
    /// </summary>
    /// <param name="code">The code in the body.</param>
    [Theory]
    [InlineData("NO_PAYMENT_PROFILE")]
    [InlineData("BILLING_DECLINED")]
    public async Task RenewAsync_OutOfFunds_IsRefusedWithItsReason(string code)
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        harness.Server.Interceptor = request => request.Method == HttpMethod.Post
            ? ScriptedHandler.Reply(HttpStatusCode.UnprocessableEntity, "{\"code\":\"" + code + "\"}")
            : null;
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), 1, null);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.InsufficientFunds, result.Reason);
    }

    /// <summary>
    /// Payment required is not documented for a renewal, so the call throws and nothing is reported as refused.
    /// </summary>
    [Fact]
    public async Task RenewAsync_PaymentRequired_Throws()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        harness.Server.Interceptor = request => request.Method == HttpMethod.Post
            ? ScriptedHandler.Reply(HttpStatusCode.PaymentRequired, "{\"code\":\"PAYMENT_REQUIRED\"}")
            : null;
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), 1, null);

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => harness.Plugin.RenewAsync(context, CancellationToken.None));
    }

    /// <summary>A renewal the state of the domain does not allow is refused with the generic reason.</summary>
    [Fact]
    public async Task RenewAsync_Conflict_IsRefusedWithTheGenericReason()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        harness.Server.Interceptor = request => request.Method == HttpMethod.Post
            ? ScriptedHandler.Reply(HttpStatusCode.Conflict, "{\"code\":\"SOMETHING_ELSE\"}")
            : null;
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), 1, null);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
    }

    /// <summary>A domain that is not open for a transfer, answered with a conflict, is not allowed.</summary>
    [Fact]
    public async Task TransferAsync_DomainNotOpenForTransfer_IsTransferNotAllowed()
    {
        var harness = new GoDaddyHarness();
        harness.Server.Interceptor = request => request.Method == HttpMethod.Post
            ? ScriptedHandler.Reply(HttpStatusCode.Conflict, "{\"code\":\"SOMETHING_ELSE\"}")
            : null;

        var result = await harness.Plugin.TransferAsync(Transfer(harness), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.TransferNotAllowed, result.Reason);
    }

    /// <summary>A transfer without a consent address is refused with the generic reason and nothing is sent.</summary>
    [Fact]
    public async Task TransferAsync_NoConsentAddress_IsRefusedWithTheGenericReasonAndNothingIsSent()
    {
        var harness = new GoDaddyHarness();
        var context = Transfer(harness) with { Connection = harness.Connection() with { ClientIp = null } };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// The check on an order says it still polls while the domain is pending, and gives the expiry once active.
    /// </summary>
    [Fact]
    public async Task CheckDomainActiveAsync_PendingThenActive_StopsPollingWhenActive()
    {
        var harness = new GoDaddyHarness();
        var domain = harness.Hold(Name, held => held.Status = "PENDING_SETUP");

        var pending = await harness.Plugin.CheckDomainActiveAsync(harness.ContextOf(Name), CancellationToken.None);
        domain.Status = "ACTIVE";
        var active = await harness.Plugin.CheckDomainActiveAsync(harness.ContextOf(Name), CancellationToken.None);

        Assert.True(pending.Value?.RequiresPolling);
        Assert.False(active.Value?.RequiresPolling);
        Assert.Equal(domain.Expires, active.Value?.ExpiresAt);
    }

    /// <summary>An order that failed is refused, so the host stops polling for it.</summary>
    [Fact]
    public async Task CheckDomainActiveAsync_FailedOrder_IsRefused()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name, domain => domain.Status = "FAILED_TRANSFER_IN");

        var result = await harness.Plugin.CheckDomainActiveAsync(harness.ContextOf(Name), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
    }

    /// <summary>A rejected key pair on a write is an access refusal and is logged by status and code only.</summary>
    [Fact]
    public async Task RenewAsync_Forbidden_IsAccessDeniedAndLoggedByStatusAndCodeOnly()
    {
        var harness = new GoDaddyHarness();
        harness.Hold(Name);
        harness.Server.Interceptor = request => request.Method == HttpMethod.Post
            ? ScriptedHandler.Reply(
                HttpStatusCode.Forbidden,
                "{\"code\":\"ACCESS_DENIED\",\"message\":\"example.com\"}")
            : null;
        var context = new RegistrarRenewContext(harness.Connection(), harness.DomainOf(Name), 1, null);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        var line = Assert.Single(harness.Logger.MessagesAt(LogLevel.Warning));
        Assert.Contains("403", line, StringComparison.Ordinal);
        Assert.Contains("ACCESS_DENIED", line, StringComparison.Ordinal);
        Assert.DoesNotContain(Name, line, StringComparison.Ordinal);
    }
}
