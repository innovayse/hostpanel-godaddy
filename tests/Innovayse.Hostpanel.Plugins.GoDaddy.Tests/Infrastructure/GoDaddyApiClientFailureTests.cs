using System.Net;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain;
using Innovayse.Hostpanel.Plugins.GoDaddy.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Infrastructure;

/// <summary>How a refusal is told from an unknown result, and what a refusal leaves in the log.</summary>
public sealed class GoDaddyApiClientFailureTests
{
    /// <summary>The consent the purchases of these tests send.</summary>
    private static readonly GoDaddyConsent Consent = new(GoDaddyHarness.Now, "203.0.113.10", ["DNRA"]);

    /// <summary>Builds the purchase the failure tests send.</summary>
    /// <param name="rig">The rig that holds the domain.</param>
    /// <returns>The purchase.</returns>
    private static GoDaddyPurchase Purchase(ClientRig rig)
    {
        return new GoDaddyPurchase(rig.Domain, 1, false, false, [], FakeContacts.Roles(), Consent);
    }

    /// <summary>
    /// A 404 on the read of one domain says the account does not hold it by its status alone: the documentation names
    /// no code for it. It is a failure of the reply and is not logged, because it is an expected answer.
    /// </summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("{\"code\":\"SOME_CODE\",\"message\":\"No such domain.\"}")]
    [InlineData("{\"message\":\"No such domain.\"}")]
    [InlineData("<html>Not Found</html>")]
    [InlineData("")]
    public async Task GetDomainAsync_NotFound_IsNotFoundWhateverTheBodyAndNotLogged(string body)
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, body);

        var reply = await rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(GoDaddyFailure.NotFound, reply.Failure);
        Assert.Empty(rig.Logger.Entries);
    }

    /// <summary>The zone of a domain the account does not hold is answered the same way.</summary>
    [Fact]
    public async Task GetRecordsAsync_NotFound_IsNotFound()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, "{}");

        var reply = await rig.Client.GetRecordsAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(GoDaddyFailure.NotFound, reply.Failure);
    }

    /// <summary>
    /// A 404 on any other call is not understood: it can be a wrong path or a name the plugin did not read, so the
    /// call throws instead of reporting a missing domain, and a purchase is never reported as refused on a guess.
    /// </summary>
    [Fact]
    public async Task PurchaseAsync_NotFound_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, "{}");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.PurchaseAsync(rig.Connection, Purchase(rig), CancellationToken.None));
    }

    /// <summary>A 404 on a change of a domain that was just read is not understood either.</summary>
    [Fact]
    public async Task ChangeDomainAsync_NotFound_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.NotFound, "{}");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.ChangeDomainAsync(
                rig.Connection,
                rig.Domain,
                GoDaddyDomainChange.Lock(false),
                CancellationToken.None));
    }

    /// <summary>A redirect is not an answer of the API, so the call throws.</summary>
    [Fact]
    public async Task GetDomainAsync_Redirect_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Found, string.Empty);

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None));
    }

    /// <summary>A refused key pair is an access failure by status alone, whatever the body says.</summary>
    [Fact]
    public async Task GetDomainAsync_Unauthorized_IsAccessDenied()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Unauthorized, "not json at all");

        var reply = await rig.Client.GetDomainAsync(rig.Connection, rig.Domain, CancellationToken.None);

        Assert.Equal(GoDaddyFailure.AccessDenied, reply.Failure);
    }

    /// <summary>
    /// A refused purchase is logged with the operation, the status and the code, and with nothing else.
    /// </summary>
    [Fact]
    public async Task PurchaseAsync_Refusal_LogsOnlyTheOperationTheStatusAndTheCode()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"DOMAIN_NOT_AVAILABLE\",\"message\":\"example.com is taken for jane.doe@example.test\"}");

        var reply = await rig.Client.PurchaseAsync(rig.Connection, Purchase(rig), CancellationToken.None);

        Assert.Equal(GoDaddyFailure.DomainUnavailable, reply.Failure);
        var line = Assert.Single(rig.Logger.MessagesAt(LogLevel.Warning));
        Assert.Contains("Purchase", line, StringComparison.Ordinal);
        Assert.Contains("422", line, StringComparison.Ordinal);
        Assert.Contains("DOMAIN_NOT_AVAILABLE", line, StringComparison.Ordinal);
        Assert.DoesNotContain("example.com", line, StringComparison.Ordinal);
        Assert.DoesNotContain("jane.doe", line, StringComparison.Ordinal);
        Assert.DoesNotContain(GoDaddyHarness.Secret, line, StringComparison.Ordinal);
    }

    /// <summary>
    /// A sentence that echoes a code is not a code: the failure comes from the structured code only, and a refusal the
    /// plugin cannot place makes the purchase throw, with the status and the lack of a code in the log.
    /// </summary>
    [Fact]
    public async Task PurchaseAsync_CodeOnlyInTheMessage_Throws()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"message\":\"DOMAIN_NOT_AVAILABLE: example.com\"}");

        var thrown = await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.PurchaseAsync(rig.Connection, Purchase(rig), CancellationToken.None));

        Assert.DoesNotContain("example.com", thrown.Message, StringComparison.Ordinal);
        Assert.Contains("code none", Assert.Single(rig.Logger.MessagesAt(LogLevel.Warning)), StringComparison.Ordinal);
    }

    /// <summary>A code of an unexpected shape is dropped and never reaches the log or the exception.</summary>
    [Fact]
    public async Task PurchaseAsync_CodeOfAnUnexpectedShape_IsDroppedFromTheLog()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"example.com is taken\"}");

        var thrown = await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.PurchaseAsync(rig.Connection, Purchase(rig), CancellationToken.None));

        var line = Assert.Single(rig.Logger.MessagesAt(LogLevel.Warning));
        Assert.DoesNotContain("example.com", line + thrown.Message, StringComparison.Ordinal);
        Assert.Contains("code none", line, StringComparison.Ordinal);
    }

    /// <summary>
    /// The two funding codes of the error guide are a refusal for lack of funds, and nothing was bought.
    /// </summary>
    /// <param name="code">The code in the body.</param>
    [Theory]
    [InlineData("NO_PAYMENT_PROFILE")]
    [InlineData("BILLING_DECLINED")]
    public async Task PurchaseAsync_FundingCode_IsInsufficientFunds(string code)
    {
        var rig = ClientRig.Answering(HttpStatusCode.UnprocessableEntity, "{\"code\":\"" + code + "\"}");

        var reply = await rig.Client.PurchaseAsync(rig.Connection, Purchase(rig), CancellationToken.None);

        Assert.Equal(GoDaddyFailure.InsufficientFunds, reply.Failure);
        Assert.Contains(code, Assert.Single(rig.Logger.MessagesAt(LogLevel.Warning)), StringComparison.Ordinal);
    }

    /// <summary>
    /// Payment required is not a status the documentation gives for a purchase, so the call throws instead of
    /// guessing that the account is out of funds.
    /// </summary>
    [Fact]
    public async Task PurchaseAsync_PaymentRequired_Throws()
    {
        var rig = ClientRig.Answering(HttpStatusCode.PaymentRequired, "{\"code\":\"PAYMENT_REQUIRED\"}");

        await Assert.ThrowsAsync<GoDaddyUnexpectedReplyException>(
            () => rig.Client.PurchaseAsync(rig.Connection, Purchase(rig), CancellationToken.None));
    }

    /// <summary>A conflict on a transfer says the domain is not open for it, with no code needed.</summary>
    [Fact]
    public async Task TransferInAsync_Conflict_IsAStateConflict()
    {
        var rig = ClientRig.Answering(HttpStatusCode.Conflict, "{\"code\":\"SOMETHING_ELSE\"}");
        var transfer = new GoDaddyTransfer(rig.Domain, "AUTH-1", 1, false, FakeContacts.Roles(), Consent);

        var reply = await rig.Client.TransferInAsync(rig.Connection, transfer, CancellationToken.None);

        Assert.Equal(GoDaddyFailure.StateConflict, reply.Failure);
    }

    /// <summary>
    /// A rejected authorization code has no documented field path, so it is a generic rejection, and the code is never
    /// logged.
    /// </summary>
    [Fact]
    public async Task TransferInAsync_AuthCodeRejected_IsInvalidRequestAndTheCodeIsNotLogged()
    {
        var rig = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"INVALID_BODY\",\"fields\":"
            + "[{\"code\":\"INVALID\",\"path\":\"authCode\",\"message\":\"AUTH-SECRET-1 is wrong\"}]}");
        var transfer = new GoDaddyTransfer(rig.Domain, "AUTH-SECRET-1", 1, false, FakeContacts.Roles(), Consent);

        var reply = await rig.Client.TransferInAsync(rig.Connection, transfer, CancellationToken.None);

        Assert.Equal(GoDaddyFailure.InvalidRequest, reply.Failure);
        Assert.All(
            rig.Logger.Entries,
            entry => Assert.DoesNotContain("AUTH-SECRET-1", entry.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A rejected contact is told by the documented path of its field; a rejected nameserver has no documented path, so
    /// it is a generic rejection.
    /// </summary>
    [Fact]
    public async Task ChangeAsync_RejectedFields_AreToldApartByTheDocumentedPaths()
    {
        var servers = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"INVALID_BODY\",\"fields\":[{\"path\":\"nameServers[0]\"}]}");
        var contact = ClientRig.Answering(
            HttpStatusCode.UnprocessableEntity,
            "{\"code\":\"INVALID_BODY\",\"fields\":[{\"path\":\"contactRegistrant.email\"}]}");

        var serversReply = await servers.Client.ChangeDomainAsync(
            servers.Connection,
            servers.Domain,
            GoDaddyDomainChange.Servers(["bad.example.net"]),
            CancellationToken.None);
        var contactReply = await contact.Client.ChangeContactsAsync(
            contact.Connection,
            contact.Domain,
            FakeContacts.Roles(),
            CancellationToken.None);

        Assert.Equal(GoDaddyFailure.InvalidRequest, serversReply.Failure);
        Assert.Equal(GoDaddyFailure.ContactInvalid, contactReply.Failure);
    }
}
